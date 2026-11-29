using BepInEx.Logging;
using FG.Common;
using FG.Common.Audio;
using FGClient;
using FGClient.Rendering.XRay;
using FGClient.UI;
using FGTools.Config;
using FGTools.HarmonyPatches;
using FGTools.Internal;
using FGTools.Internal.Extensions;
using FGTools.LocalServer;
using FGTools.Services.Logic;
using FGTools.UI;
using FMOD.Studio;
using Levels.Progression;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.Json;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using static FGTools.Config.Config;
using static FGTools.Internal.Extensions.FLZ_Extensions;
using static FGTools.Services.LocalizationService;
using static FGTools.States.Logic.FGTStateManager;
using static FGTools.UI.ReadyPopups;

namespace FGTools.Services
{
    internal class SpeedrunService : FGTService
    {
        public class SpeedrunSaveJson
        {
            public Dictionary<string, float> saveData { get; set; }
        }

        internal class Speedrun(int attempt)
        {
            public struct Progression(SpeedrunProgressionType type, float value)
            {
                public SpeedrunProgressionType Type = type;
                public float Value = value;
            }

            public int Attempt = attempt;
            public float RunningTime;
            public Dictionary<int, Progression> CheckpointProgression = [];

            public void AddProgression(SpeedrunProgressionType type, int num, float reachTime)
            {
                CheckpointProgression[num] = new(type, reachTime);
            }

            public override string ToString()
            {
                return $"{Attempt} - {RunningTime} [{CheckpointProgression.Count}]";
            }
        }

        internal bool IsSepeedrunsDisabled => SpeedrunState == RunState.TimeAttack || SpeedrunState == RunState.TempDisabled;

        const string SNAPSHOT_KEY = "SFX_TimeAttack_Snapshot_TimeStop";
        string _timerText;
        int _checkpointNum = 0;
        int _lapNum = 0;
        readonly StringBuilder _stat = new();
        float _previousSaveTime;
        GameObject _timerObject;
        GameObject _checkpointPopup;
        SkipRoundButton _restartButton;
        GameObject _splitTimeText;
        GameObject _lapTimeText;
        float _lastSceneTime = 0;
        bool _allowTimerBeActive;
        TimeAttackLapDisplay _display;
        string _infoStat;
        string _latestRunScene;
        SpeedrunSaveJson _latestSave;
        Speedrun _currentRun;
        readonly List<Speedrun> _runsHistory = [];

        public override void RegisterService()
        {
            LoadData();
            GameActions.OnLapComplete += new System.Action(() => { SaveRunTimer(SpeedrunProgressionType.Lap); });
            GameActions.OnCheckpointReached += new System.Action<MPGNetObject, CheckpointZone>((MPGNetObject obj, CheckpointZone zone) => 
            {
                if (SpeedrunState != RunState.Running)
                    return;

                SaveRunTimer(SpeedrunProgressionType.Checkpt, zone);
            });
            GameActions.OnQualified += new System.Action(() => 
            { 
                SaveRunTimer(SpeedrunProgressionType.Qual); 
            });
            GameActions.OnEliminated += new System.Action(() => 
            { 
                SaveRunTimer(SpeedrunProgressionType.Elim); 
            });
            GameActions.OnWon += new System.Action(() => 
            { 
                SaveRunTimer(SpeedrunProgressionType.Win); 
            });
        }

        float FindFastestProgression(int checkpoint)
        {
            var time = _runsHistory.Where(run => run.CheckpointProgression.TryGetValue(checkpoint, out var prog) && prog.Type == SpeedrunProgressionType.Checkpt).Select(run => run.CheckpointProgression[checkpoint].Value).DefaultIfEmpty().Min();
            return time == 0 ? _currentRun.RunningTime : time;
        }

        internal void EndCurrentRun()
        {
            if (_currentRun == null)
                return;

            _runsHistory.Add(_currentRun);
            _currentRun = null;
        }

        void TryToConvertOldData()
        {
            if (!File.Exists(Launcher.RunsData))
                return;

            var all = File.ReadAllLines(Launcher.RunsData);
            foreach (string line in all)
            {
                var split = line.Split(':');
                _latestSave.saveData[split[0]] = float.Parse(split[1]);
            }
            FGTLog(LogLevel.Info, base.GetType(), $"CONVERT: Total lines parsed: {all.Length}. New lines: {_latestSave.saveData.Count}");
            File.Delete(Launcher.RunsData);
            WriteSave();
        }

        void WriteSave() => File.WriteAllText(Launcher.RunsDataNew, JsonSerializer.Serialize<SpeedrunSaveJson>(_latestSave));

        public void LoadData()
        {
            try
            {
                if (File.Exists(Launcher.RunsDataNew))
                {
                    _latestSave = JsonSerializer.Deserialize<SpeedrunSaveJson>(File.ReadAllText(Launcher.RunsDataNew));
                }
                else
                {
                    _latestSave = new()
                    {
                        saveData = []
                    };
                    TryToConvertOldData();
                }
            }
            catch
            {
                File.Delete(Launcher.RunsDataNew);
                LoadData();
            }
        }

        public enum SpeedrunProgressionType
        {
            Checkpt,
            Qual,
            Elim,
            Win,
            Lap,
            None
        }

        public enum RunState
        {
            Inactive,
            Respawned,
            Running,
            Finish,
            TimeAttack,
            TempDisabled
        }

        public RunState SpeedrunState;


        public string ReturnTimerText()
        {
            return _timerText;
        }

        public float ReturnCurrentTime()
        {
            return _currentRun.RunningTime;
        }

        public string ReturnLatestScene()
        {
            return _latestRunScene;
        }

        public void SetLatestSceneTime(float data)
        {
            _lastSceneTime = data;
        }

        public string ReturnLatestSceneTime()
        {
            return ReturnTimeAsString(_lastSceneTime, false, true);
        }

        public void TriggerSpeedrunContinueModal(bool winScreen = false, VictoryScreenViewModel player = null)
        {
            if (FGBehaviour.FGCC == null)
            {
                FLZ_Extensions.ForceExit();
                return;
            }

            if (StateManager.IsFGC)
                SpeedrunContinePopup(GetRunTime(CGM._round.Id), winScreen, player);
            else
                SpeedrunContinePopup(GetRunTime(_latestRunScene), winScreen, player);
        }

        internal void TriggerSpeedrunRestart()
        {
            if (QualLevel.Value == QualType.LoadRandomRoundAfter)
                SpeedrunRestart();
            else
                FLZ_Extensions.ForceExit();
        }

        public string CreateSplitTimeText(float splitTime, bool isPositive)
        {
            string locText = Resources.FindObjectsOfTypeAll<LocalisedStrings>().FirstOrDefault().GetString(isPositive ? "timeattack_split_result_slower" : "timeattack_split_result_faster");
            string splitText = (isPositive ? "+ " : "") + ReturnTimeAsString(splitTime, false, true, true);
            return string.Format(locText, splitText);
        }

        public void UpdateTimer(bool debug)
        {
            if (_currentRun == null) return;

            if (SpeedrunState == RunState.Running && _restartButton != null && !_restartButton.gameObject.activeSelf)
                _restartButton.gameObject.SetActive(true);

            if (!debug)
                _currentRun.RunningTime += GameStateView.Instance.SimulationDeltaTime;
            else
                _currentRun.RunningTime += Time.deltaTime;

            if (SpeedrunState != RunState.Respawned)
                try { _lapTimeText.GetComponent<TextMeshProUGUI>()?.SetText($"{ReturnTimeAsString(_currentRun.RunningTime, true)}"); } catch { }
            else
                try { _lapTimeText.GetComponent<TextMeshProUGUI>()?.SetText($"{ReturnTimeAsString(0, true)}"); } catch { }

        }

        internal void PrepareForGameplay()
        {
            _runsHistory.Clear();

            LoadUI();
            HandleState(RunState.Respawned);

            if (!FMODTool.CreateFMODEvent(SNAPSHOT_KEY, out _))
                FGTLog(LogLevel.Warning, GetType(), "Unable to create snapshot event");
        }

        public void LoadUI()
        {
            if (CGM == null)
                return;

            var UIManager = CGM._inGameUiManager.gameObject;

            _timerObject = GetChild(UIManager, "GameplayTimeAttackViewModel");

            if (_timerObject == null)
            {
                ReadyPopups.ErrorPopup("skibidi ohio sigma");
                return;
            }

            _timerObject.SetActive(true);
            _checkpointPopup = GetChild(UIManager, "SplitTime");
            _splitTimeText = GetChild(UIManager, "SplitTimeText");
            _splitTimeText.gameObject.SetActive(false);
            _restartButton = GetChild(CGM._inGameUiManager._inGameUiStates[2].gameObject, "ResetTimeAttackLap").GetComponent<SkipRoundButton>();
            _lapTimeText = GetChild(UIManager, "LapTimeText");
            _restartButton?.gameObject.SetActive(false);
            _restartButton?.SetHoldTimeRequired(SPRespawnCD.Value);
            var lap = GetChild(UIManager, "PB_UI_TimeAttack_LapTimer");
            if (lap != null)
            {
                _display = lap.GetComponent<TimeAttackLapDisplay>();
                _display.Init(CGM);
            }
            if (CGM.GameRules.ScoreDisplayMode != ScoreDisplayModes.None)
            {
                if (!FGTServiceManager.GetService<RoundOptionsService>().ReturnLatestOptions().TimeLimit)
                {
                    _timerObject.transform.localPosition = new Vector3(750, 0, 0);
                    _checkpointPopup.transform.localPosition = new Vector3(-450, 0, 0);
                }
                else
                {
                    _timerObject.transform.localPosition = CGM.GameRules.TeamCount switch
                    {
                        1 => new Vector3(-250f, 0, 0),
                        2 => new Vector3(-400f, 0, 0),
                        3 => new Vector3(-450f, 0, 0),
                        4 => new Vector3(-490f, 0, 0),
                        _ => new Vector3(-300f, 0, 0),
                    };
                }
            }

            _display._timeAttackIsTimerPaused = false;
            _display._timeAttackLapTimeAnimation.Play("UI_HUD_TimeAttack_LapTime_Base");
            _display.TryTimeAttackPulseTimer(new(102, null));
        }

        public void TriggerTimer(bool on)
        {
            _allowTimerBeActive = on;
        }

        public override void UpdateService()
        {
          
            if (StateManager.IsInGameplay && SpeedrunMode.Value && _allowTimerBeActive)
            {
                if (SpeedrunState == RunState.Running)
                    UpdateTimer(false);

                if (SpeedrunState == RunState.Respawned && FGBehaviour != null)
                {
                    if (!SPInstaStart.Value)
                    {
                        var dive = FGBehaviour.FGCC.DiveMotorTask;
                        var move = FGBehaviour.FGCC.MoveMotorTask;

                        if (FGBehaviour.FGCC.CanMove && move != null && dive != null && move.isRequested || dive.isRequested)
                            HandleState(RunState.Running);
                    }
                    else
                        HandleState(RunState.Running);
                }
            }
        }

        public void HandleState(RunState newState)
        {
            if (IsSepeedrunsDisabled && (newState == RunState.TempDisabled || newState == RunState.TimeAttack || newState == RunState.Inactive))
                return;

            var prevState = SpeedrunState;
            SpeedrunState = newState;

            switch (newState)
            {
                case RunState.Respawned:
                    if (prevState == RunState.Running)
                        EndCurrentRun();
                    TriggerTimer(true);
                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt))
                        evt.start();
                    _lapTimeText.GetComponent<TextMeshProUGUI>().SetText(ReturnTimeAsString(0, true, true, false));
                    ResetStats();
                    if (_display != null)
                    {
                        _display._currentLocalTimeAttackLapState = TimeAttackLapState.NotStarted;
                        _restartButton?.gameObject.SetActive(false);
                        _display._timeAttackIsTimerPaused = false;
                        _display._timeAttackLapTimeAnimation.Play("UI_HUD_TimeAttack_LapTime_Base");
                        _display.TryTimeAttackPulseTimer(new(102, null));
                    }
                    _infoStat = $"{LocalizedStr("gui_attempt")}: <b>{_runsHistory.Count + 1}</b>";

                    var name = !StateManager.IsFGC ? SceneManager.GetActiveScene().name : CGM._round.Id;

                    if (IsThereBestTime(name))
                        _infoStat += $" | {LocalizedStr("gui_best_time")}: <b>{ReturnTimeAsString(GetRunTime(name), false, true)}</b>";
                    break;
                case RunState.Finish:
                    TriggerTimer(false);
                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt2))
                        evt2.start();
                    _display._currentLocalTimeAttackLapState = TimeAttackLapState.Finished;
                    _restartButton?.gameObject.SetActive(false);
                    CGM.SetClockPaused(true);
                    CGM._physicsSimulator.SetRunningPhysicsAutomatically(false);
                    XRayUtils.RemoveXRayControllerForCharacter(FGBehaviour.FGCC);
                    if (FGBehaviour.FGCC != null)
                    {
                        FGBehaviour.FGCC.RigidBody.isKinematic = true;
                        FGBehaviour.FGCC.CustomisationHandler?.HandleCostumeVisibility(false);
                        FGBehaviour.FGCC.CustomisationHandler?.HandleFallGuyVisibility(false);
                    }
                    break;
                case RunState.Running:
                    _currentRun = new(_runsHistory.Count + 1);
                    _latestRunScene = SceneManager.GetActiveScene().name;
                    TriggerTimer(true);

                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt3))
                        evt3.stop(STOP_MODE.IMMEDIATE);

                    if (SPRespawnCD.Value >= 0.3f)
                        AudioManager.PlayOneShot(AudioManager.Instance._eventMasterData.TimeAttackTimeStart);

                    if (StateManager.FGCurrentState != PlayerState.FreeCam)
                        AudioMixing.Instance.ResetTimeAttackParams();

                    if (_display != null)
                    {
                        _display._currentLocalTimeAttackLapState = TimeAttackLapState.InProgress;
                        _restartButton?.gameObject.SetActive(true);
                        _restartButton?.SetHoldTimeRequired(Config.Config.SPRespawnCD.Value);
                        _display._timeAttackIsTimerPaused = false;
                        _display._timeAttackLapTimeAnimation.Play("UI_HUD_TimeAttack_LapTime_Base");
                        _display.TryTimeAttackPulseTimer(new(102, null));
                        _display._timeAttackLapTimeAnimation.Play();
                    }
                    break;
                case RunState.Inactive:
                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt4))
                        evt4.stop(STOP_MODE.IMMEDIATE);

                    _runsHistory.Clear();

                    TriggerTimer(false);

                    if (_timerObject != null)
                        _timerObject?.SetActive(false);

                    _restartButton?.gameObject.SetActive(false);
                    _restartButton = null;
                    break;
                case RunState.TimeAttack:
                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt5))
                        evt5.stop(STOP_MODE.IMMEDIATE);

                    _runsHistory.Clear();
                    TriggerTimer(false);
                    break;
                case RunState.TempDisabled:
                    if (FMODTool.TryGetEventInstance(SNAPSHOT_KEY, out var evt6))
                        evt6.stop(STOP_MODE.IMMEDIATE);

                    _runsHistory.Clear();
                    _timerObject.gameObject.SetActive(false);
                    _restartButton?.gameObject.SetActive(false);
                    TriggerTimer(false);
                    break;
            }
        }

        public override void DrawGUI()
        {
            if (!SpeedrunMode.Value || !SpeedrunUI.Value) return;

            if (SpeedrunState == RunState.Running || SpeedrunState == RunState.Finish)
            {
                var sb = new StringBuilder();
                sb.AppendLine($"<b>{LocalizedStr("gui_run_info").ToUpper()}</b>");
                sb.AppendLine(_stat.ToString());
                sb.AppendLine(_infoStat);

                var text = sb.ToString();
                var labSize = GUI.skin.label.CalcSize(new GUIContent(text));

                var labelX = Screen.width - 300 + 5 * 2;
                var labelY = Screen.height - labSize.y + 5 * 2;

                GUI.Box(new Rect(labelX, labelY, 300 + 5 * 2, labSize.y + 5 * 2), "");
                GUI.Box(new Rect(labelX, labelY, 300 + 5 * 2, labSize.y + 5 * 2), "");

                GUI.Label(new Rect(labelX + 5, labelY + 5, 300, labSize.y), text);
            }
        }

        static string CalculateTimeDifference(float param1, float param2)
        {
            var dif = param1 - param2;
            var sign = dif == 0 ? string.Empty : (dif > 0 ? "+" : "-");

            return $"{sign}{(int)(Mathf.Abs(dif) / 60):00}:{(int)(Mathf.Abs(dif) % 60):00}.{(int)(Mathf.Abs(dif) * 1000) % 1000:000}";
        }



        public void SaveRunTimer(SpeedrunProgressionType type, CheckpointZone zone = null)
        {
            if (!SpeedrunMode.Value || IsSepeedrunsDisabled)
                return;

            switch (type)
            {
                case SpeedrunProgressionType.Checkpt:
                    _checkpointNum += 1;
                    _stat.AppendLine($"{LocalizedStr("gui_checkpoint")} №{_checkpointNum} ({_timerText}) [{CalculateTimeDifference(_currentRun.RunningTime, FindFastestProgression((int)zone.uniqueId))}]");
                    _checkpointPopup?.SetActive(true);
                    _splitTimeText?.SetActive(true);
                    _splitTimeText?.GetComponent<TextMeshProUGUI>().SetText(_timerText);
                    _currentRun.AddProgression(type, (int)zone.uniqueId, _currentRun.RunningTime);
                    break;
                case SpeedrunProgressionType.Lap:
                    _lapNum += 1;
                    _stat.AppendLine($"{LocalizedStr("gui_pizzatowerreference")} №{_lapNum}");
                    _checkpointPopup?.SetActive(true);
                    _splitTimeText?.SetActive(true);
                    _splitTimeText?.GetComponent<TextMeshProUGUI>().SetText(_timerText);
                    break;
                case SpeedrunProgressionType.Qual:
                    _stat.AppendLine($"{LocalizedStr("gui_run_qual")} {_timerText}");
                    break;
                case SpeedrunProgressionType.Elim:
                    _stat.AppendLine($"{LocalizedStr("gui_run_elim")} {_timerText}");
                    break;
                case SpeedrunProgressionType.Win:
                    _stat.AppendLine($"{LocalizedStr("gui_run_win")} {_timerText}");
                    break;
                case SpeedrunProgressionType.None:
                    break;
            }

            _previousSaveTime = _currentRun.RunningTime;
        }

        public string ReturnTimeAsString(float time, bool format = false, bool doNotSetTimerText = false, bool useScaleFactor = false, float scale = 80f)
        {
            string sign = (time < 0) ? " - " : "";

            string timeString = string.Format("{0}{1:00}:{2:00}.{3:000}", sign, Mathf.Abs((int)time) / 60, Mathf.Abs((int)time) % 60, Mathf.Abs((int)(time * 1000)) % 1000);

            if (!doNotSetTimerText)
                _timerText = timeString;

            if (!format && !useScaleFactor)
            {
                return timeString;
            }
            else if (useScaleFactor)
            {
                return string.Format("{0}{1:00}:{2:00}<size={3}%>.{4:000}</size>", sign, Mathf.Abs((int)time) / 60, Mathf.Abs((int)time) % 60, scale, Mathf.Abs((int)(time * 1000)) % 1000);
            }
            else if (format)
            {
                return string.Format("<mspace=33>{0:00}<mspace=15>:<mspace=33>{1:00}<mspace=15>.<mspace=23.5><size=70%>{2:000}", Mathf.Abs((int)time) / 60, Mathf.Abs((int)time) % 60, Mathf.Abs((int)(time * 1000)) % 1000);
            }

            return timeString;
        }

        public void ResetStats()
        {
            _previousSaveTime = 0;
            _checkpointNum = 0;
            _lapNum = 0;
            _stat.Clear();
        }

        public void NewRun()
        {
            HandleState(RunState.Respawned);
            
            var cm = Resources.FindObjectsOfTypeAll<CheckpointManager>().FirstOrDefault();
            cm?._netIDToCheckpointMap.Clear();

            var ez = Resources.FindObjectsOfTypeAll<COMMON_ObjectiveBase>().FirstOrDefault();
            ez?._charactersAchievingObjective.Clear();

            CGM.CurrentGameSession._networkTimeManager.ResetToNewRemoteTime(0);
            CGM.GetPlayerData(FGBehaviour.FGCC.NetObject.NetID).completedLevel = false;

            if (SPResetPoints.Value && CGM.GameRules.IsScoringGame)
                ServerGameStateActions.Instance.AwardPoints(FGBehaviour.FGCC.NetObject, CGM._soloScoreManager.GetSoloScore(FGBehaviour.FGCC.NetObject.NetID) * -1);
        }

        public void DoRunSave()
        {
            if (!StateManager.IsFGC)
                SaveRun(_latestRunScene, _currentRun.RunningTime);
            else
                SaveRun(CGM._round.Id, _currentRun.RunningTime);
        }

        bool IsThereBestTime(string forScene)
        {
            return _latestSave.saveData.ContainsKey(forScene);
        }

        void SaveRun(string scene, float totalTime)
        {
            _latestSave.saveData[scene] = totalTime;
            WriteSave();
        }

        public float GetRunTime(string forScene)
        {
            if (_latestSave.saveData.ContainsKey(forScene))
                return _latestSave.saveData[forScene];
            else
                return -1f;
        }

        public override void OnAppFocus(bool focus)
        {
            if (!Config.Config.PauseTimerInBackground.Value) return;

            if (SpeedrunState == RunState.Running)
                TriggerTimer(focus);
        }

        public override void OnAppQuit()
        {
        }
    }
}
