using Events;
using FG.Common;
using FG.Common.Definition;
using FGClient;
using FGClient.Rendering.XRay;
using FGClient.UI;
using FGTools.Config;
using FGTools.Internal.Extensions;
using FGTools.Services.Logic;
using FGTools.UI;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSystem.Data;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UniverseLib.UI;
using static FGTools.Internal.Extensions.FLZ_Extensions;
using static FGTools.Services.LocalizationService;
using Text = UnityEngine.UI.Text;
namespace FGTools.Services
{
    internal class PresetsService : FGTService, IFGTGUIHelper
    {
        const int CURR_PRESET_VER = 2;
        public class PresetBase
        {
            public string Name { get; set; }
            public DateTime CreationDate { get; set; }
            public PresetJson PresetContent { get; set; }
            public int Version { get; set; }
        }

        public class PresetItem(string itemId, string groupId)
        {
            public string ItemId { get; set; } = itemId;
            public string GroupId { get; set; } = groupId;
        }

        public class PresetJson
        {
            public PresetItem Color { get; set; }
            public PresetItem Pattern { get; set; }
            public PresetItem Faceplate { get; set; }
            public PresetItem Upper { get; set; }
            public PresetItem Lower { get; set; }
            public PresetItem Victory { get; set; }
            public PresetItem Nameplate { get; set; }
            public PresetItem Nickname { get; set; }
            public List<PresetItem> FirstWheel {  get; set; }
            public List<PresetItem> SecondWheel { get; set; }
        }

        public Dictionary<string, Dictionary<string, PresetBase>> Presets;
        EventSystem.Handle OnMenu;
        bool _ignoreMenu;
        string SelectedPresetPath = "...";
        string SelectedPresetName;
        Dropdown PresetsDrop;
        Text presetInfo;

        public void SetDataForPreset(string name)
        {
            var loadout = GlobalGameStateClient.Instance.PlayerProfile.CustomisationSelections;
            if (loadout == null) return;

            List<PresetItem> firstWheel = [];
            List<PresetItem> secondWheel = [];

            foreach (var item in loadout.FirstWheelOptions)
            {
                firstWheel.Add(new(item.ItemId, item.CMSGroupID));
            }

            foreach (var item in loadout.SecondWheelOptions)
            {
                secondWheel.Add(new(item.ItemId, item.CMSGroupID));
            }

            var newPreset = new PresetBase()
            {
                Name = name,
                CreationDate = DateTime.Now,
                PresetContent = new()
                {
                    Color = new(loadout.ColourOption.ItemId, loadout.ColourOption.CMSGroupID),
                    Pattern = new(loadout.PatternOption.ItemId, loadout.PatternOption.CMSGroupID),
                    Faceplate = new(loadout.FaceplateOption.ItemId, loadout.FaceplateOption.CMSGroupID),
                    Lower = new(loadout.CostumeBottomOption.ItemId, loadout.CostumeBottomOption.CMSGroupID),
                    Upper = new(loadout.CostumeTopOption.ItemId, loadout.CostumeTopOption.CMSGroupID),
                    Victory = new(loadout.VictoryPoseOption.ItemId, loadout.VictoryPoseOption.CMSGroupID),
                    Nameplate = new(loadout.NameplateOption.ItemId, loadout.NameplateOption.CMSGroupID),
                    Nickname = new(loadout.NicknameOption.ItemId, loadout.NicknameOption.CMSGroupID),
                    FirstWheel = firstWheel,
                    SecondWheel = secondWheel,
                },
                Version = CURR_PRESET_VER
            };
            var path = Path.Combine(Launcher.PresetsDir, $"FGTPreset_{name}.json");

            File.WriteAllText(path, JsonSerializer.Serialize(newPreset));
            if (Presets.ContainsKey(name)) Presets.Remove(name);

            Presets.Add(newPreset.Name, new() { { path, newPreset } });
        }

        public string PreviewPresetContent(string name)
        {
            var preset = PresetFromPath(Path.Combine(Launcher.PresetsDir, name));
            if (preset == null) return string.Empty;

            if (preset.Version != CURR_PRESET_VER) return "Unsupported outdated preset, you may recreate it (sorry!!)";

            int wheelIndex = 1;
            int[] idx = new int[3];
            for (int i = 0; i < idx.Length; i++)
            {
                idx[i] = 1;
            }

            var sb = new StringBuilder();
            sb.AppendLine($"<b>{LocalizedStr("gui_preset_info")} | {LocalizedStr("gui_preset_date")}: {preset.CreationDate}</b>\n".ToUpper());
            sb.AppendLine($"- {LocalizedStr("gui_preset_color")}: <color=grey><i>{preset.PresetContent.Color.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetColourOptionWithId(preset.PresetContent.Color.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_pattern")}: <color=grey><i>{preset.PresetContent.Pattern.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetSkinPatternOptionWithId(preset.PresetContent.Pattern.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_faceplate")}: <color=grey><i>{preset.PresetContent.Faceplate.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetFaceplateOptionWithId(preset.PresetContent.Faceplate.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_upper")}: <color=grey><i>{preset.PresetContent.Upper.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetUpperCostumeWithId(preset.PresetContent.Upper.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_bottom")}: <color=grey><i>{preset.PresetContent.Lower.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetLowerCostumeWithId(preset.PresetContent.Lower.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_nickname")}: <color=grey><i>{preset.PresetContent.Nickname.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetNicknameOptionWithId(preset.PresetContent.Nickname.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_nameplate")}: <color=grey><i>{preset.PresetContent.Nameplate.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetNameplateOptionWithId(preset.PresetContent.Nameplate.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"- {LocalizedStr("gui_preset_win_anim")}: <color=grey><i>{preset.PresetContent.Victory.ItemId}</i></color> - <i>{CustomisationManager.Instance.GetVictoryOptionWithId(preset.PresetContent.Victory.ItemId, true).DisplayName}</i>");
            sb.AppendLine($"");

            foreach (var wheel in new[] { preset.PresetContent.FirstWheel, preset.PresetContent.SecondWheel })
            {
                foreach (var item in wheel)
                {
                    string type = "";
                    int index = -1;
                    string dispName = "";

                    switch (item.GroupId)
                    {
                        case "cosmetics_emotes":
                            type = "gui_preset_emotes";
                            dispName = CustomisationManager.Instance.GetEmoteOptionWithId(item.ItemId, true).DisplayName;
                            index = idx[0]++;
                            break;
                        case "cosmetics_emoticons":
                            type = "gui_preset_emoticon";
                            dispName = CustomisationManager.Instance.GetEmoticonOptionWithId(item.ItemId, true).DisplayName;
                            index = idx[1]++;
                            break;
                        case "cosmetics_phrases":
                            type = "gui_preset_phrase";
                            dispName = CustomisationManager.Instance.GetPhraseOptionWithId(item.ItemId, true).DisplayName;
                            index = idx[2]++;
                            break;
                        default:
                            dispName = $"Not Supported ({item.GroupId})";
                            break;
                    }

                    sb.AppendLine($"- {LocalizedStr(wheel == preset.PresetContent.FirstWheel ? "gui_preset_first_wheel" : "gui_preset_second_wheel")} {wheelIndex} ({LocalizedStr(type)} {index}): <color=grey><i>{item.ItemId}</i></color> - <i>{dispName}</i>");
                    wheelIndex++;
                }
                wheelIndex = 1;
                sb.AppendLine($"");
            }

            return sb.ToString();
        }


        public void SetPreset(string name, bool ignoreMenu, bool silent = false)
        {
            var preset = PresetFromPath(Path.Combine(Launcher.PresetsDir, name));
            if (preset == null)
                return;

            var nicknames = Resources.FindObjectsOfTypeAll<NicknamesSO>().FirstOrDefault()?.Nicknames;

            var sect = GlobalGameStateClient.Instance.PlayerProfile.CustomisationSelections;

            sect.ColourOption = CustomisationManager.Instance.GetColourOptionWithId(preset.PresetContent.Color.ItemId, true);
            sect.PatternOption = CustomisationManager.Instance.GetSkinPatternOptionWithId(preset.PresetContent.Pattern.ItemId, true);
            sect.FaceplateOption = CustomisationManager.Instance.GetFaceplateOptionWithId(preset.PresetContent.Faceplate.ItemId, true);
            sect.CostumeTopOption = CustomisationManager.Instance.GetUpperCostumeWithId(preset.PresetContent.Upper.ItemId, true);
            sect.CostumeBottomOption = CustomisationManager.Instance.GetLowerCostumeWithId(preset.PresetContent.Lower.ItemId, true);
            sect.VictoryPoseOption = CustomisationManager.Instance.GetVictoryOptionWithId(preset.PresetContent.Victory.ItemId, true);
            sect.NameplateOption = CustomisationManager.Instance.GetNameplateOptionWithId(preset.PresetContent.Nameplate.ItemId, true);
            sect.NicknameOption = CustomisationManager.Instance.GetNicknameOptionWithId(preset.PresetContent.Nickname.ItemId, true);

            PopulateWheel(preset.PresetContent.FirstWheel, sect.FirstWheelOptions);
            PopulateWheel(preset.PresetContent.SecondWheel, sect.SecondWheelOptions);

            FGTServiceManager.GetService<EventService>().SetEventValue("LatestUserPreset", name);

            if (!StateManager.IsInGameplay && !StateManager.IsInEditor)
            {
                var mmm = Resources.FindObjectsOfTypeAll<MainMenuManager>().FirstOrDefault();
                mmm?.ApplyOutfit();
                _ignoreMenu = ignoreMenu;
                if (!silent)
                    mmm?.ShowMainMenu(false, true, false);
            }
            else
            {
                FallguyCustomisationHandler handler = null;

                if (StateManager.IsInGameplay)
                    handler = FGBehaviour.GetComponent<FallguyCustomisationHandler>();
                //else if (StateManager.IsInEditor)
                //    handler = Resources.FindObjectsOfTypeAll<FallguyCustomisationHandler>().FirstOrDefault();


                if (handler == null)
                    return;

                handler.UpdateColourOption(sect.ColourOption);
                handler.UpdateCostumeOption(sect.CostumeTopOption, false);
                handler.UpdateCostumeOption(sect.CostumeBottomOption, false);
                handler.UpdateFaceplateColours(sect.FaceplateOption);
                handler.UpdatePatternTexture(sect.PatternOption);

                CustomisationManager.Instance.ApplyCustomisationsToFallGuy(handler.gameObject, sect, -1);
                XRayUtils.RemoveXRayControllerForCharacter(handler.gameObject.GetComponent<FallGuysCharacterController>());
            }
        }

        static void PopulateWheel(List<PresetItem> presetWheel, Il2CppReferenceArray<ItemDefinitionSO> wheel)
        {
            int i = 0;

            foreach (var item in presetWheel)
            {
                switch (item.GroupId)
                {
                    case "cosmetics_emotes":
                        wheel[i] = CustomisationManager.Instance.GetEmoteOptionWithId(item.ItemId, true);
                        break;
                    case "cosmetics_emoticons":
                        wheel[i] = CustomisationManager.Instance.GetEmoticonOptionWithId(item.ItemId, true);
                        break;
                    case "cosmetics_phrases":
                        wheel[i] = CustomisationManager.Instance.GetPhraseOptionWithId(item.ItemId, true);
                        break;
                }

                i++;
            }
        }

        void OnMenuEnter(OnMainMenuDisplayed evt)
        {
            if (!_ignoreMenu && Config.Config.AutoSetPreset.Value)
            {
                string value = FGTServiceManager.GetService<EventService>().ReturnStringEventValue("LatestUserPreset");

                if (string.IsNullOrEmpty(value))
                    return;

                var preset = PresetFromPath(value);
                if (preset == null)
                    return;

                SetPreset(value, true, true);
                CreateNotification(LocalizedStr("latest_preset_set_title"), LocalizedStr("latest_preset_set_desc", [preset.Name]), FGT_Info_Color, 5);
            }
        }

        PresetBase PresetFromPath(string path)
        {
            try
            {
                if (File.Exists(path))
                    return JsonSerializer.Deserialize<PresetBase>(File.ReadAllText(path));
            }
            catch (Exception ex)
            {
                FGTLog(BepInEx.Logging.LogLevel.Error, GetType(), $"{nameof(PresetFromPath)}\n\n{ex}");
            }

            return null;
        }

        public override void RegisterService()
        {
            Presets = [];
            foreach (var file in Directory.GetFiles(Launcher.PresetsDir))
            {
                try
                {
                    var presetBase = JsonSerializer.Deserialize<PresetBase>(File.ReadAllText(file));
                    Presets.Add(presetBase.Name, new() { { file, presetBase } });
                }
                catch { }
            }

            FGTLog(BepInEx.Logging.LogLevel.Info, GetType(), $"Found \"{Presets.Count}\" presets.");
            OnMenu = Broadcaster.Instance.Register<OnMainMenuDisplayed>(new Action<OnMainMenuDisplayed>(OnMenuEnter));
        }

        public override void DrawGUI()
        {
        }

        public void SetUIReferences(object[] data)
        {
            PresetsDrop = (Dropdown)data[0];
            presetInfo = (Text)data[1];

            InitPresetsDrop();
        }

        void InitPresetsDrop()
        {
            PresetsDrop.ClearOptions();

            Il2CppSystem.Collections.Generic.List<string> a = new();
            a.Add(LocalizedStr("dropdown_placeholder"));
            foreach (string preset in Presets.Keys)
            {
                if (!a.Contains(preset))
                    a.Add(preset);
            }

            PresetsDrop.AddOptions(a);
            PresetsDrop.Hide();

            OnPresetsDropSelect(0);
        }

        public void OnPresetsDropSelect(int index)
        {
            if (index == 0)
            {
                presetInfo.text = LocalizedStr("gui_presets_desc");
                return;
            }

            SelectedPresetPath = Presets[PresetsDrop.options[index].text].Keys.First();
            presetInfo.text = PreviewPresetContent(SelectedPresetPath);
            SelectedPresetName = PresetsDrop.options[index].text;
        }

        public void TryDeletePreset()
        {
            if (SelectedPresetPath != "default")
            {
                ReadyPopups.AreYouSurePopup($"{LocalizedStr("gui_preset_delete_act", [SelectedPresetName])}", popAct: new Action<bool>((bool wasOk) =>
                {
                    if (wasOk)
                    {
                        File.Delete(Path.Combine(SelectedPresetPath));
                        if (Presets.ContainsKey(SelectedPresetName)) Presets.Remove(SelectedPresetName);

                        InitPresetsDrop();
                    }
                }));
            }
        }
        
        public void TryUsePreset()
        {
            if (SelectedPresetPath != "default")
                SetPreset(SelectedPresetPath, true);
            else
                ReadyPopups.ErrorPopup(LocalizedStr("gui_default_load"));
        }

        public void MakeNewPresetPopup()
        {
            AddCMSString("preset_holder", $"{LocalizedStr("preset_holder")}");

            UniversalUI.SetUIActive(UniverseGUID, false); 
            FGToolsUI.Instance.UIRoot.gameObject.SetActive(false); 
            StateManager.InternalState.LoaderUIToggle = false;

            PopupManager.Instance.Show(PopupInteractionType.Error, new ModalMessageWithInputFieldData
            {
                Title = LocalizedStr("newpreset_title"),
                Message = LocalizedStr("newpreset_desc"),
                LocaliseMessage = UIModalMessage.LocaliseOption.NotLocalised,
                LocaliseTitle = UIModalMessage.LocaliseOption.NotLocalised,
                ModalType = UIModalMessage.ModalType.MT_OK_CANCEL,
                OkButtonType = UIModalMessage.OKButtonType.Default,
                OnInputFieldModalClosed = DelegateSupport.ConvertDelegate<ModalMessageWithInputFieldViewModel.ModalMessageClosedDelegate>(new Action<bool, string>((wasOk, input) =>
                {
                    if (string.IsNullOrEmpty(input)) return;

                    if (wasOk) SetDataForPreset(input);

                    InitPresetsDrop();
                    UniversalUI.SetUIActive(UniverseGUID, true);
                    FGToolsUI.Instance.UIRoot.gameObject.SetActive(true);

                    StateManager.InternalState.LoaderUIToggle = true;
                })),
                InputTextPlaceholder = "preset_holder",
                AllowBlankMessage = false
            });
        }

        public override void UpdateService()
        {
            if (SceneManager.GetActiveScene().name != "MainMenu")
            {
                _ignoreMenu = false;     
            }
        }

        public void RefreshUI()
        {
            InitPresetsDrop();
        }

        public void OnUIDestroy()
        {
        }

        public void OnUICreated()
        {
        }

        public override void OnAppFocus(bool focus)
        {

        }

        public override void OnAppQuit()
        {

        }
    }
}
