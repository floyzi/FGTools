extern alias wle;
using Catapult.Network.Gateway;
using FG.Common;
using FG.Common.CMS;
using FGClient;
using FGClient.CatapultServices;
using FGClient.UI.Core;
using FGTools.Internal.Behaviours;
using FGTools.Services;
using FGTools.States.Logic;
using HarmonyLib;
using System;
using System.IO;
using static FGTools.Internal.Extensions.FLZ_Extensions;
using static FGTools.Services.LocalizationService;
using static FGTools.States.Logic.FGTStateManager;

namespace FGTools.HarmonyPatches
{
    public class GlobalPatches : FGTBase
    {
        [HarmonyPatch(typeof(FraggleLevelDataRepository), nameof(FraggleLevelDataRepository.OnFailure)), HarmonyPrefix]
        static bool OnFailure(FraggleLevelDataRepository __instance, string error, Action<Exception> onRequestFailedAction, LevelLookupKey levelLookup = null)
        {
            try
            {
                var service = FGTServiceManager.GetService<RoundLoaderService>();
                StateManager.RoundLoadingAllowed = true;
                UIManager.Instance.HideScreen<LoadingSpinnerScreenViewModel>();
                service.preloadedDTO = null;
                service.LevelInfo.text = $"<b>{LocalizedStr("failed_desc_new")}</b>\n\n{LocalizedStr("gui_fgc_not_found")}\n\n({error} | {levelLookup.ShareCode})";
            }
            catch { }
            return false;
        }

        [HarmonyPatch(typeof(EOSAntiCheatService), nameof(EOSAntiCheatService.Init)), HarmonyPrefix]
        static bool EACPatch(EOSAntiCheatService __instance)
        {
            __instance.SetAllowOnlinePlay(false, LocalizedStr("fgt_eac_error"), false);
            return false;
        }

        [HarmonyPatch(typeof(FallguyCustomisationHandler), nameof(FallguyCustomisationHandler.Init)), HarmonyPrefix]
        static bool LodPatch(FallguyCustomisationHandler __instance)
        {
            //terrible solution that i should relook later
            if (__instance.GetComponent<FallGuysCharacterControllerInput>()) __instance._shouldApplyLods = false;
            return true;
        }


        [HarmonyPatch(typeof(AFKManager), nameof(AFKManager.Init)), HarmonyPrefix]
        static bool Start(AFKManager __instance)
        {
            __instance.enabled = false;
            return false;
        }

        [HarmonyPatch(typeof(CameraDirector), nameof(CameraDirector.UpdateAudioListenerTransform))]
        [HarmonyPrefix]
        static bool UpdateAudioListenerTransform(CameraDirector __instance)
        {
            if (StateManager.FGCurrentState != PlayerState.FreeCam)
                return true;

            var listener = AudioManager.HasInstance ? AudioManager.Instance.Listener : null;
            if (listener == null)
                return true;

            listener.transform.SetPositionAndRotation(FallGuyBehaviour.Instance.FreeCamera.CAM.transform.position, FallGuyBehaviour.Instance.FreeCamera.CAM.transform.rotation);
            return false;
        }

        [HarmonyPatch(typeof(BootSplashScreenViewModel), nameof(BootSplashScreenViewModel.Awake)), HarmonyPrefix]
        static bool Awake(BootSplashScreenViewModel __instance)
        {
            __instance._slideTime = 0.75f;
            __instance._slideFadeTime = 0.25f;

            if (File.Exists(Launcher.Splash))
                __instance._slides.Add(GetSpriteFromFile(Launcher.Splash, 1920, 1080));

            return true;
        }

        [HarmonyPatch(typeof(LoadingScreenViewModel), nameof(LoadingScreenViewModel.Update)), HarmonyPostfix]
        static void UpdateDisplay(LoadingScreenViewModel __instance)
        {
            if (!Config.Config.ChangeLoadingScreen.Value) return;

            if (File.Exists(Launcher.LoadingScreen) && __instance._loadingScreenImage.sprite.name != Path.GetFileNameWithoutExtension(Launcher.LoadingScreen))
                __instance._loadingScreenImage.sprite = GetSpriteFromFile(Launcher.LoadingScreen, 1920, 1080);

            __instance.ShowGameplayLoop = false;
        }

        [HarmonyPatch(typeof(ToolTipViewModel), nameof(ToolTipViewModel.TipText), MethodType.Setter), HarmonyPostfix]
        static void UpdateDisplay(ToolTipViewModel __instance, string value)
        {
            if (LocalServerService.IsServerInOperation && Config.Config.ShowFGTTips.Value)
            {
                var tips = CMSLoader.Instance.CMSData.ToolTipsData["fgt"]._tips;
                var tip = tips[UnityEngine.Random.RandomRange(0, tips.Count)];

                value = __instance._activeControllerStringGlyph.ParseStringWithActiveController(tip._localisedStringtext.Text);
            }
        }

        [HarmonyPatch(typeof(TitleScreenViewModel), nameof(TitleScreenViewModel.ExitTitleScreen)), HarmonyPrefix]
        static bool ExitSplashscreen(TitleScreenViewModel __instance)
        {
            __instance.ClearViewModel();
            StateManager.HandleFGTState(FGTStateManager.ToolsState.CMSParsed);
            FGTServiceManager.GetService<OnlineCheckService>().Run();
            return false;
        }


        //[HarmonyPatch(typeof(MainMenuShowSelectorPlayButtonViewModel), nameof(MainMenuShowSelectorPlayButtonViewModel.Play)), HarmonyPrefix]
        //static bool Play(MainMenuShowSelectorPlayButtonViewModel __instance)
        //{
        //    AudioManager.PlayOneShot(AudioManager.EventMasterData.MainMenuPlay);

        //    var gui = FGToolsUI.NewGUI.Instance;
        //    gui.ToggleUI(true);

        //    if (StateManager.InternalState.LoaderUIToggle)
        //        return false;

        //    gui.GoToTab(Tab.RoundLoader, SubLevel.Default);
        //    gui.GoToTab(Tab.RoundLoader_Main, SubLevel.RoundLoader);
        //    return false;
        //}

        [HarmonyPostfix]
        [HarmonyPatch(typeof(CatapultServicesManager), nameof(CatapultServicesManager.BuildCatapultConfig))]
        static void BuildCatapultConfig(CatapultServicesManager __instance, ref CatapultGatewayConnection.Config __result)
        {
            PlatformServices.Instance._antiCheatClientService.Cast<EOSAntiCheatService>().AllowOnlinePlay = true;
            //__result.LoginServerHost = new("http://127.0.0.1:10002/api/v1", -1);
            //__result.GatewayServerHost = new WebSocketNetworkHost("127.0.0.1", 10003, false).Cast<INetworkHost>();
            __result.Platform = "switch";
        }

        [HarmonyPatch(typeof(LeaveMatchPopupManager), nameof(LeaveMatchPopupManager.OnClose)), HarmonyPrefix]
        static bool OnClose(LeaveMatchPopupManager __instance, bool wasOk)
        {
            if (wasOk)
            {
                if (StateManager.ExploreState == null)
                    __instance.LeaveMatch();
                else
                    StateManager.QuitExplore();
                FGTServiceManager.GetService<StatisticsService>().ProcessNewRound(StatisticsService.RoundResult.Leave);
            }
            return true;
        }

        [HarmonyPatch(typeof(GenericCelebrationPreviewViewModel), nameof(GenericCelebrationPreviewViewModel.ShowFullScreenPopup)), HarmonyPrefix]
        static bool ShowFullScreenPopup()
        {
            if (MenuAudioProvider.instance == null)
                return true;

            AudioManager.PlayOneShot(AudioManager.EventMasterData.GenericPopUpAppears, default);
            UIManager.Instance.ShowScreen<CelebrationPreviewFullscreenPopupViewModel>(new ScreenMetaData
            {
                ScreenStack = ScreenStackType.Popup,
                RewiredMap = 5,
                UseScrim = true,
                Transition = ScreenTransitionType.FadeInAndOut,
                Data = new CelebrationPreviewFullscreenPopupData
                {
                    MuteAnimation = false,
                }
            });


            MenuAudioProvider.instance.needToFadeOut = true;
            MenuAudioProvider.instance.celebrationPreview = true;

            return false;
        }

        [HarmonyPatch(typeof(CelebrationPreviewFullscreenPopupViewModel), nameof(CelebrationPreviewFullscreenPopupViewModel.CloseScreen)), HarmonyPrefix]
        static bool CloseScreen(CelebrationPreviewFullscreenPopupViewModel __instance)
        {
            if (MenuAudioProvider.instance == null)
                return true;

            AudioManager.PlayOneShot(AudioManager.EventMasterData.GenericCancel, default);
            __instance.HideScreen();

            MenuAudioProvider.instance.celebrationPreview = false;
            MenuAudioProvider.instance.needToFadeIn = true;

            return false;
        }

        [HarmonyPatch(typeof(ClientGameManager), nameof(ClientGameManager.HandleServerSpawnNetObject)), HarmonyPrefix]
        static bool CloseScreen(ClientGameManager __instance, GameMessageServerSpawnObject spawnMessage)
        {
            if (spawnMessage.NetObjectSpawnData.SpawnObjectType == EnumSpawnObjectType.PLAYER)
            {
                var spwnData = spawnMessage.NetObjectSpawnData.AdditionalSpawnData.Cast<PlayerSpawnData>();
                if (spwnData.AccountId == GlobalGameStateClient.Instance.GetLocalClientAccountID())
                    spwnData._customisationSelections = GlobalGameStateClient.Instance.PlayerProfile.CustomisationSelections;
            }
            return true;
        }

        [HarmonyPatch(typeof(StateGameLoading), nameof(StateGameLoading.Initialise)), HarmonyPrefix]
        static bool CloseScreen(ClientGameManager __instance)
        {
            if (!LocalServerService.IsServerInOperation && GlobalGameStateClient.Instance.NetworkManager != null && GlobalGameStateClient.Instance.NetworkManager.IsConnected)
                FGTStateManager.StateManager.HandleFGTState(ToolsState.OnlineGameActive);

            return true;
        }
    }

}
