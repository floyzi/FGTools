extern alias wle;
using BepInEx.Unity.IL2CPP.Utils.Collections;
using Events;
using FG.Common;
using FG.Common.Fraggle;
using FG.Common.UGCNetworking;
using FGClient;
using FGClient.UI;
using FGClient.UI.Core;
using FGTools.Content;
using FGTools.Services;
using FGTools.Services.Logic;
using FGTools.UI.Tabs.Logic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.UI;
using UniverseLib.UI;
using UniverseLib.UI.Models;
using static FGTools.Internal.Extensions.FLZ_Extensions;
using static FGTools.Services.LocalizationService;
using static FGTools.UI.FGToolsUI;
using static FGTools.UI.ReadyPopups;

namespace FGTools.UI.Tabs
{
    internal class ImgInFgcTab : UITab<MediaService>
    {
        public ImgInFgcTab() : base(Tab.IMG2FGCLoader, FGTServiceManager.GetService<MediaService>())
        {
            StatePerGroup = new()  
            {
                { new GroupPolicy(ObjectGroup.Editor, GroupOperation.Interactable), () => false },
                { new GroupPolicy(ObjectGroup.Menu, GroupOperation.Interactable), () => true },
                { new GroupPolicy(ObjectGroup.Gameplay, GroupOperation.Interactable), () => false },
                { new GroupPolicy(ObjectGroup.Loading, GroupOperation.Interactable), () => false }
            };
        }

        internal string imgHeight = "75";
        internal string imgWidth = "75";
        public bool shouldDeleteWhitePixels = false;
        public bool shouldDeleteBlackPixels = false;
        public bool isDigital = false;
        ButtonRef _genLevelBtn;
        internal override string TabName => "gui_img2fgc_tab";
        internal override string TabTitle => "gui_img2fgc";

        internal override void Draw(GameObject root)
        {
            ControlledObject = UIFactory.CreateVerticalGroup(root, $"Tab_{Tab}", true, true, true, true, 2, new Vector4(2, 2, 2, 2));
            UIFactory.SetLayoutElement(ControlledObject, minHeight: 25, flexibleHeight: 0);

            TryDrawUI(() => FGTTargetSettings.Img2Fgc, ControlledObject, new(() =>
            {
                //image input file name area
                GameObject img2fgc_imageName = UIFactory.CreateHorizontalGroup(ControlledObject, "imageNameGroup", true, true, true, true, 5, new Vector4(2f, 2f, 2f, 2f), default, null);
                Text img2fgc_imgName = UIFactory.CreateLabel(img2fgc_imageName, "imgNameHint", $"{LocalizedStr("gui_img2fgc_img_name")}", TextAnchor.UpperLeft, default, true, 14);
                UIFactory.SetLayoutElement(img2fgc_imgName.gameObject, minWidth: 110, flexibleWidth: 0);
                InputFieldRef img2fgcInput = UIFactory.CreateInputField(img2fgc_imageName, "imageNameInput", $"{LocalizedStr("inputfield_placeholder")}");
                img2fgcInput.Text = Service.imgPath;
                img2fgcInput.OnValueChanged += input => { Service.imgPath = input; };
                UIFactory.SetLayoutElement(img2fgcInput.UIRoot, minHeight: 25, flexibleHeight: 0, flexibleWidth: 9999);

                ButtonRef imagesFolderBtn = UIFactory.CreateButton(img2fgc_imageName, "openImgFolder", $"{LocalizedStr("gui_folder")}", null);
                imagesFolderBtn.OnClick += () => { Application.OpenURL(Launcher.ImgDir); };
                //UIFactory.SetLayoutElement(imagesFolderBtn.GameObject, minHeight: 25, flexibleHeight: 0);
                UIFactory.SetLayoutElement(imagesFolderBtn.Component.gameObject, minWidth: 100, minHeight: 25, flexibleWidth: 0, flexibleHeight: 0);

                //width height area
                GameObject img2fgc_imagescale = UIFactory.CreateHorizontalGroup(ControlledObject, "imageNameGroup", false, true, true, true, 2, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(img2fgc_imagescale, minHeight: 25, flexibleHeight: 0);

                Text img2fgc_wh = UIFactory.CreateLabel(img2fgc_imagescale, "imgWhHint", $"{LocalizedStr("gui_img2fgc_wh")}", TextAnchor.UpperLeft, default, true, 14);
                UIFactory.SetLayoutElement(img2fgc_wh.gameObject, minWidth: 110, flexibleWidth: 0);

                InputFieldRef img2fgc_width = UIFactory.CreateInputField(img2fgc_imagescale, "imageNameInput", $"{LocalizedStr("inputfield_placeholder")}");
                img2fgc_width.Text = imgWidth;
                img2fgc_width.Component.characterLimit = 5;
                img2fgc_width.OnValueChanged += input => { imgWidth = input; };

                UIFactory.SetLayoutElement(img2fgc_width.Component.gameObject, minWidth: 100, minHeight: 25, flexibleWidth: 9999, flexibleHeight: 0);

                InputFieldRef img2fgc_height = UIFactory.CreateInputField(img2fgc_imagescale, "imageNameInput", $"{LocalizedStr("inputfield_placeholder")}");
                img2fgc_height.Text = imgHeight;
                img2fgc_height.Component.characterLimit = 5;
                img2fgc_height.OnValueChanged += input => { imgHeight = input; };
                UIFactory.SetLayoutElement(img2fgc_height.Component.gameObject, minWidth: 170, minHeight: 25, flexibleWidth: 9999, flexibleHeight: 0);

                GameObject img2fgc_bools = UIFactory.CreateHorizontalGroup(ControlledObject, "img2fgcBools", false, true, true, true, 2, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(img2fgc_bools, minHeight: 25, flexibleHeight: 0);

                GameObject img2fgc_sdbt = UIFactory.CreateToggle(img2fgc_bools, "img2fgc_sdbt", out Toggle img2fgc_sdbtToggle, out Text img2fgc_sdbtToggle_t);
                UIFactory.SetLayoutElement(img2fgc_sdbt.gameObject, minWidth: 170, minHeight: 25, flexibleWidth: 9999, flexibleHeight: 0);

                img2fgc_sdbtToggle_t.text = $"{LocalizedStr("gui_img2fgc_should_del_black")}";
                img2fgc_sdbtToggle.isOn = false;
                img2fgc_sdbtToggle.onValueChanged.AddListener(new Action<bool>(t => { shouldDeleteBlackPixels = t; }));

                GameObject img2fgc_sdwt = UIFactory.CreateToggle(img2fgc_bools, "img2fgc_sdwt", out Toggle img2fgc_sdwtToggle, out Text img2fgc_sdwtToggle_t);
                UIFactory.SetLayoutElement(img2fgc_sdwt, flexibleWidth: 9999);
                img2fgc_sdwtToggle_t.text = $"{LocalizedStr("gui_img2fgc_should_del_white")}";
                img2fgc_sdwtToggle.isOn = false;
                img2fgc_sdwtToggle.onValueChanged.AddListener(new Action<bool>(t => { shouldDeleteWhitePixels = t; }));

                GameObject img2fgc_dt = UIFactory.CreateToggle(img2fgc_bools, "img2fgc_dt", out Toggle img2fgc_dtToggle, out Text img2fgc_dtToggle_t);
                UIFactory.SetLayoutElement(img2fgc_dt, flexibleWidth: 9999);
                img2fgc_dtToggle_t.text = $"{LocalizedStr("gui_img2fgc_digital")}";
                img2fgc_dtToggle.isOn = false;
                img2fgc_dtToggle.onValueChanged.AddListener(new Action<bool>(t => { isDigital = t; }));

                GameObject img2fgc_actions = UIFactory.CreateHorizontalGroup(ControlledObject, "img2fgcActions", false, true, true, true, 2, new Vector4(2, 2, 2, 2));
                UIFactory.SetLayoutElement(img2fgc_actions, minHeight: 25, flexibleHeight: 0);
                _genLevelBtn = UIFactory.CreateButton(img2fgc_actions, "genLevel", $"{LocalizedStr("gui_img2fgc_gen_level")}", null);
                _genLevelBtn.OnClick += () => { IMG2FGCAlert(); };
                UIFactory.SetLayoutElement(_genLevelBtn.GameObject, minHeight: 25, flexibleHeight: 0, flexibleWidth: 9999);

                GameObject imageViewport = UIFactory.CreateVerticalGroup(ControlledObject, "ImageViewport", false, false, true, true, bgColor: new(1, 1, 1, 0), childAlignment: TextAnchor.MiddleCenter);
                UIFactory.SetLayoutElement(imageViewport, flexibleWidth: 9999, flexibleHeight: 9999);

                GameObject imageHolder = UIFactory.CreateUIObject("ImageHolder", imageViewport);
                LayoutElement imageLayout = UIFactory.SetLayoutElement(imageHolder, 356, 170, 0, 0);

                GameObject actualImageObj = UIFactory.CreateUIObject("ActualImage", imageHolder);
                RectTransform actualRect = actualImageObj.GetComponent<RectTransform>();
                actualRect.anchorMin = new(0, 0);
                actualRect.anchorMax = new(1, 1);
                actualImageObj.AddComponent<Image>().sprite = GetSpriteFromFile(Launcher.AssetsDir + "obedguyslore.png", 356, 170);
                GameObject img2fgc_about = UIFactory.CreateLabel(ControlledObject, "img2fgc_about", $"{LocalizedStr("gui_img2fgc_desc")}\n{LocalizedStr("gui_img2fgc_credits")}", TextAnchor.LowerCenter, default, true, 14).gameObject;
                UIFactory.SetLayoutElement(img2fgc_about.gameObject, preferredHeight: 1000, flexibleHeight: 9999, flexibleWidth: 9999);
            }));
        }

        void IMG2FGCAlert()
        {
            if (File.Exists(Launcher.IMG2FGCExe))
            {
                DoModal(new(LocalizedStr("img2fgc_title"), $"<size=70%>{LocalizedStr("img2fgc_desc")}</size>", UIModalMessage.ModalType.MT_OK_CANCEL, UIModalMessage.OKButtonType.Disruptive, new Action<bool>((wasok) =>
                {
                    if (!wasok) return;

                    var args =
                        $"--path-to-file \"{Path.Combine(Launcher.ImgDir, FGTServiceManager.GetService<MediaService>().imgPath)}\" " +
                        $"--width \"{imgWidth}\" " +
                        $"--height \"{imgHeight}\" " +
                        $"--isDigital \"{isDigital}\" " +
                        $"--shouldDeleteBlackPixels \"{shouldDeleteBlackPixels}\" " +
                        $"--shouldDeleteWhitePixels \"{shouldDeleteWhitePixels}\"";

                    var proc = new Process
                    {
                        StartInfo = new ProcessStartInfo
                        {
                            FileName = "cmd.exe",
                            Arguments = $"/c \"\"{Launcher.IMG2FGCExe}\" {args}\"",
                            WorkingDirectory = Path.GetDirectoryName(Launcher.IMG2FGCExe),
                            UseShellExecute = true,
                        },
                        EnableRaisingEvents = true
                    };

                    proc.Start();

                    CoroutineRunner.Instance.StartCoroutine(WaitForGen(proc).WrapToIl2Cpp());
                }), hideLvl: ModalHideGUIType.ShowOnCancel));
            }
            else
            {
                DoModal(new(LocalizedStr("img2fgc_get_title"), $"<size=70%>{LocalizedStr("img2fgc_get_desc")}</size>", UIModalMessage.ModalType.MT_OK_CANCEL, UIModalMessage.OKButtonType.Disruptive, new Action<bool>((wasok) =>
                {
                    if (!wasok) return;

                    CoroutineRunner.Instance.StartCoroutine(GetImg2Fgc().WrapToIl2Cpp());
                }), hideLvl: ModalHideGUIType.ShowOnCancel));
            }
        }

        IEnumerator GetImg2Fgc()
        {
            _genLevelBtn.Component.interactable = false;
            UIManager.Instance.ShowScreen<LoadingSpinnerScreenViewModel>(new() { UseScrim = true });
            var success = false;

            try
            {
                var releases = UnityWebRequest.Get(Img2FgcReleases);
                yield return releases.BeginWebRequest();

                if (releases.responseCode < 200 || releases.responseCode > 299)
                {
                    CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_release_fail", [releases.responseCode]), FGT_Error_Color);
                    yield break;
                }
                
                JsonElement releasesJson = default;
                try
                {
                    releasesJson = JsonSerializer.Deserialize<JsonElement>(releases.downloadHandler.text);
                    if (releasesJson.ValueKind != JsonValueKind.Array) throw new InvalidDataException();
                }
                catch (Exception ex)
                {
                    CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_release_parse_fail", [ex]), FGT_Error_Color);
                    yield break;
                }

                if (!releasesJson.EnumerateArray().FirstOrDefault().TryGetProperty("assets_url", out var assetUrl)) yield break;

                var asset = UnityWebRequest.Get(assetUrl.GetString());
                yield return asset.BeginWebRequest();

                if (asset.responseCode < 200 || asset.responseCode > 299)
                {
                    CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_asset_fail", [asset.responseCode]), FGT_Error_Color);
                    yield break;
                }

                JsonElement assetsJson = default;
                try
                {
                    assetsJson = JsonSerializer.Deserialize<JsonElement>(asset.downloadHandler.text);
                    if (assetsJson.ValueKind != JsonValueKind.Array) throw new InvalidDataException();
                }
                catch (Exception ex)
                {
                    CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_asset_parse_fail", [ex]), FGT_Error_Color);
                    yield break;
                }

                var freshAsset = assetsJson.EnumerateArray().FirstOrDefault();
                if (!freshAsset.TryGetProperty("browser_download_url", out var downloadUrl)) yield break;

                var res = UnityWebRequest.Get(downloadUrl.GetString());
                CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_start", [freshAsset.GetProperty("updated_at").GetDateTime()]), FGT_Info_Color);

                yield return res.BeginWebRequest();

                if (res.responseCode < 200 || res.responseCode > 299)
                {
                    CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_build_fail", [res.responseCode]), FGT_Error_Color);
                    yield break;
                }

                File.WriteAllBytes(Launcher.IMG2FGCExe, res.downloadHandler.data);
                success = true;
                CreateNotification(LocalizedStr("img2fgc_get_notif"), LocalizedStr("img2fgc_get_end"), FGT_Info_Color);
            }
            finally
            {
                _genLevelBtn.Component.interactable = true;
                UIManager.Instance.HideScreen<LoadingSpinnerScreenViewModel>();

                if (!success && File.Exists(Launcher.IMG2FGCExe))
                    File.Delete(Launcher.IMG2FGCExe);
            }
        }

        IEnumerator WaitForGen(Process proc)
        {
            _genLevelBtn.Component.interactable = false;
            UIManager.Instance.ShowScreen<LoadingSpinnerScreenViewModel>(new() { UseScrim = true });

            while (!proc.HasExited)
                yield return null;

            _genLevelBtn.Component.interactable = true;
            UIManager.Instance.HideScreen<LoadingSpinnerScreenViewModel>();

            var lvl = Path.Combine(Application.persistentDataPath, "Img2FGC.json");

            if (!File.Exists(lvl))
            {
                ErrorPopup($"{LocalizedStr("img2fgc_uhh")}");
                yield break;
            }

            var proxy = wle.FG.Common.LevelEditorManagerProxy.Instance;

            var options = LevelEditorOptionsSingleton.Instance;
            var commonManager = FraggleCommonManager.Instance;
            var json = File.ReadAllText(lvl);

            var metadata = new Il2CppReferenceArray<LevelVersionMetadataDto>(1);

            var config = new Il2CppSystem.Collections.Generic.Dictionary<string, Il2CppSystem.Object>();
            config.Add("ingame_theme", isDigital ? "theme_vanilla" : "theme_retro");
            config.Add("time_limit_seconds", 240);
            config.Add("qualification_percentage", 70);

            metadata[0] = new LevelVersionMetadataDto()
            {
                Version = 1,
                Title = "Image To FGC Level",
                Description = "Image To FGC Level",
                ClientVersion = Application.version,
                Config = config,
                SceneUrl = "file://" + lvl,
                GameModeId = "GAMEMODE_GAUNTLET",
                LevelThemeId = isDigital ? " THEME_VANILLA" : "THEME_RETRO"
            };

            var dto = new LevelAggregateDto()
            {
                ShareCode = "0000-0000-0000",
                Author = new(),
                VersionHistory = metadata
            };

            wle.FG.Common.LevelEditorManagerProxy.LevelEditorLevels.ResetCurrentLevelAndClearList();
            var level = wle.FG.Common.LevelEditorManagerProxy.LevelEditorLevels.Add(dto, true);
            level ??= new wle.LevelEditorLevel(wle.FG.Common.LevelEditorManagerProxy.LevelEditorLevels, 0);

            options.StartMode = LevelEditorOptionsSingleton.StartModeType.Load;
            proxy.BlockInputForLoading = true;
            proxy.ShowLoadingScreen();

            var loader = wle.LevelLoader.CreateLevelLoaderFromDownloadedJSON(json, dto);
            wle.FG.Common.LevelEditorManagerProxy.LevelEditorLevels.SetCurrentLevel(level);
            options.ClearGameModeRulebookValues();

            level._levelJSON = UGCNFetchedString.CreatePreFetchedResource(json);
            level.levelLoader = loader;
            commonManager.IsInLevelEditor = true;
            Broadcaster.Instance.RaiseEvent<LevelEditorEnterEvent>(new(null, LevelEditorElementType.Unknown));
        }

        internal override void Refresh()
        {
        }

        internal override void Destroy()
        {
        }
    }
}
