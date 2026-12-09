using System;
using AccessMaze;
using IsometricPrototype.Login;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace IsometricPrototype.Tests
{
    public sealed class LoginTerminalTests
    {
        private const string LoginScenePath = "Assets/IsometricPrototype/Scenes/LoginScene.unity";
        private const string PrototypeScenePath = "Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity";
        private const string TestPrefsPrefix = "AccessMaze.UnitTest.LoginSettings.";

        [TearDown]
        public void TearDown()
        {
            LoginSettingsStore.DeleteKeys(TestPrefsPrefix);
        }

        [Test]
        public void SectorCatalog_HasSixSectors_AndOnlySec03IsPlayableDemo()
        {
            Assert.AreEqual(6, LoginSectorCatalog.Sectors.Length);
            Assert.AreEqual(1, LoginSectorCatalog.PlayableCount);

            Assert.AreEqual("SEC-01", LoginSectorCatalog.Sectors[0].Id);
            Assert.AreEqual("借来的钥匙", LoginSectorCatalog.Sectors[0].Name);
            Assert.IsFalse(LoginSectorCatalog.Sectors[0].IsPlayable);

            LoginSectorInfo sec03 = LoginSectorCatalog.FindSector("SEC-03");
            Assert.AreEqual("SEC-03", sec03.Id);
            Assert.AreEqual("隔离作业", sec03.Name);
            Assert.IsTrue(sec03.IsPlayable);
            Assert.AreEqual("Isometric25DPrototype", sec03.TargetSceneName);

            Assert.AreEqual("SEC-06", LoginSectorCatalog.Sectors[5].Id);
            Assert.AreEqual("最终审计", LoginSectorCatalog.Sectors[5].Name);
            Assert.IsFalse(LoginSectorCatalog.Sectors[5].IsPlayable);

            Assert.AreEqual(6, LoginSectorCatalog.ControlBindings.Length);
            Assert.AreEqual(3, LoginSectorCatalog.CoreRules.Length);
        }

        [Test]
        public void SettingsStore_SaveLoadReset_AndAudioVolumeApplyCorrectly()
        {
            float previousVolume = AudioListener.volume;
            try
            {
                LoginSettingsStore.DeleteKeys(TestPrefsPrefix);
                LoginSettingsData loadedDefault = LoginSettingsStore.Load(TestPrefsPrefix);
                Assert.AreEqual(80, loadedDefault.MasterVolume);
                Assert.AreEqual(65, loadedDefault.BgmVolume);
                Assert.AreEqual(85, loadedDefault.SfxVolume);
                Assert.AreEqual(LoginDisplayMode.BorderlessFullscreen, loadedDefault.DisplayMode);
                Assert.AreEqual(1, loadedDefault.ResolutionIndex);
                Assert.IsFalse(loadedDefault.HasSavedProgress);

                var custom = new LoginSettingsData
                {
                    MasterVolume = 42,
                    BgmVolume = 30,
                    SfxVolume = 95,
                    DisplayMode = LoginDisplayMode.Windowed,
                    ResolutionIndex = 2,
                    LastSectorId = "SEC-03"
                };

                LoginSettingsStore.Save(custom, TestPrefsPrefix);
                LoginSettingsData reloaded = LoginSettingsStore.Load(TestPrefsPrefix);
                Assert.AreEqual(custom, reloaded);
                Assert.IsTrue(reloaded.HasSavedProgress);

                LoginSettingsStore.ApplyAudio(reloaded);
                Assert.AreEqual(0.42f, AudioListener.volume, 0.001f);

                LoginSettingsData reset = LoginSettingsStore.ResetToDefaults(TestPrefsPrefix, preserveProgress: true);
                Assert.AreEqual(80, reset.MasterVolume);
                Assert.AreEqual(LoginDisplayMode.BorderlessFullscreen, reset.DisplayMode);
                Assert.AreEqual(1, reset.ResolutionIndex);
                Assert.AreEqual("SEC-03", reset.LastSectorId);
            }
            finally
            {
                AudioListener.volume = previousVolume;
            }
        }

        [Test]
        public void LoginScene_SaveAndReload_RetainsSkinHoverScriptsAndPostProcessing()
        {
            SceneSetup[] previousSetup = EditorSceneManager.GetSceneManagerSetup();
            string copyPath = "Assets/IsometricPrototype/Tests/EditMode/LoginSceneRoundTrip_" + Guid.NewGuid().ToString("N") + ".unity";
            try
            {
                Scene scene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
                Assert.IsTrue(EditorSceneManager.SaveScene(scene, copyPath, saveAsCopy: true));
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                Scene reloaded = EditorSceneManager.OpenScene(copyPath, OpenSceneMode.Single);

                LoginScreenController controller = UnityEngine.Object.FindFirstObjectByType<LoginScreenController>();
                Assert.IsNotNull(controller);
                var serializedController = new SerializedObject(controller);
                UnityEngine.Object skin = serializedController.FindProperty("uiSkin").objectReferenceValue;
                LoginPointerHoverNotifier[] hoverComponents = controller.GetComponentsInChildren<LoginPointerHoverNotifier>(true);
                Volume volume = UnityEngine.Object.FindFirstObjectByType<Volume>();
                Assert.IsNotNull(volume);
                VolumeProfile profile = volume.sharedProfile;
                Assert.IsNotNull(profile);

                {
                    Assert.AreEqual("Assets/AccessMaze/Generated/UiV2/UiSkinV2.asset", AssetDatabase.GetAssetPath(skin), "皮肤必须在保存并重载后仍引用项目资产。");
                    Assert.AreEqual(5, hoverComponents.Length, "五个菜单的悬停组件必须在重载后仍能识别。");
                    for (int i = 0; i < hoverComponents.Length; i++)
                    {
                        MonoScript script = MonoScript.FromMonoBehaviour(hoverComponents[i]);
                        Assert.AreEqual("Assets/IsometricPrototype/Runtime/Login/LoginPointerHoverNotifier.cs", AssetDatabase.GetAssetPath(script), "悬停组件必须引用独立持久脚本。");
                    }

                    Assert.IsTrue(profile.TryGet(out ColorAdjustments colorAdjustments), "后处理配置必须保留色彩调整组件。");
                    Assert.IsTrue(profile.TryGet(out Vignette vignette), "后处理配置必须保留暗角组件。");
                    if (colorAdjustments != null)
                        Assert.AreEqual(AssetDatabase.GetAssetPath(profile), AssetDatabase.GetAssetPath(colorAdjustments), "色彩调整必须保存为配置子资产。");
                    if (vignette != null)
                        Assert.AreEqual(AssetDatabase.GetAssetPath(profile), AssetDatabase.GetAssetPath(vignette), "暗角必须保存为配置子资产。");
                    foreach (GameObject root in reloaded.GetRootGameObjects())
                    {
                        foreach (Transform node in root.GetComponentsInChildren<Transform>(true))
                            Assert.Zero(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject), node.name + " 不应包含丢失的脚本。");
                    }
                }
            }
            finally
            {
                if (previousSetup.Length > 0)
                    EditorSceneManager.RestoreSceneManagerSetup(previousSetup);
                else
                    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                AssetDatabase.DeleteAsset(copyPath);
            }
        }

        [Test]
        public void LoginScene_BuildOrder_Typography_EventSystem_AndVisionConeStayInsideRoom()
        {
            Assert.IsTrue(System.IO.File.Exists(LoginScenePath), "LoginScene.unity 尚未生成，请先运行 Tools/Setup Login Scene。");

            EditorBuildSettingsScene[] buildScenes = EditorBuildSettings.scenes;
            Assert.GreaterOrEqual(buildScenes.Length, 2, "Build Settings 至少应包含 LoginScene 与 Isometric25DPrototype。");
            Assert.AreEqual(LoginScenePath, buildScenes[0].path);
            Assert.IsTrue(buildScenes[0].enabled);
            Assert.AreEqual(PrototypeScenePath, buildScenes[1].path);
            Assert.IsTrue(buildScenes[1].enabled);

            Scene previousScene = EditorSceneManager.GetActiveScene();
            string previousScenePath = previousScene.path;

            Scene loginScene = EditorSceneManager.OpenScene(LoginScenePath, OpenSceneMode.Single);
            try
            {
                // 1. Exactly one EventSystem with InputSystemUIInputModule
                EventSystem[] eventSystems = UnityEngine.Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
                Assert.AreEqual(1, eventSystems.Length, "LoginScene 应有且仅有一个 EventSystem。");
                Assert.IsNotNull(eventSystems[0].GetComponent<InputSystemUIInputModule>(), "EventSystem 必须挂载 InputSystemUIInputModule。");
                Assert.IsNull(eventSystems[0].GetComponent<StandaloneInputModule>(), "不应挂载旧版 StandaloneInputModule。");

                // 2. CanvasScaler 1600x900 + unified AaYuanWeiTuSi typography
                LoginScreenController controller = UnityEngine.Object.FindFirstObjectByType<LoginScreenController>();
                Assert.IsNotNull(controller, "LoginScene 缺少 LoginScreenController。");

                UnityEngine.UI.CanvasScaler scaler = controller.GetComponent<UnityEngine.UI.CanvasScaler>();
                Assert.IsNotNull(scaler);
                Assert.AreEqual(UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize, scaler.uiScaleMode);
                Assert.AreEqual(new Vector2(1600f, 900f), scaler.referenceResolution);

                Font expectedFont = ProjectTypography.LoadPrimaryFont();
                UnityEngine.UI.Text[] allTexts = controller.GetComponentsInChildren<UnityEngine.UI.Text>(true);
                Assert.Greater(allTexts.Length, 25, "登录界面文字节点数量过少。");
                for (int i = 0; i < allTexts.Length; i++)
                {
                    Assert.AreSame(expectedFont, allTexts[i].font, $"文本节点 {allTexts[i].name} 未使用项目主字体 AaYuanWeiTuSi。");
                    Assert.AreEqual(FontStyle.Normal, allTexts[i].fontStyle, $"文本节点 {allTexts[i].name} 不应叠加粗体/斜体。");
                }

                // 3. VisionCone strict room floor containment & occlusion across full [-26°, +26°] sweep
                LoginBackdropDirector director = UnityEngine.Object.FindFirstObjectByType<LoginBackdropDirector>();
                Assert.IsNotNull(director, "LoginScene 缺少 LoginBackdropDirector。");
                Assert.IsNotNull(director.VisionCone, "LoginBackdropDirector 未绑定 ProjectedVisionCone。");

                Physics2D.SyncTransforms();
                int totalOccludedAcrossSweep = 0;
                const int angleSamples = 13;
                for (int step = 0; step < angleSamples; step++)
                {
                    float t = step / (float)(angleSamples - 1);
                    float angle = Mathf.Lerp(-director.SweepHalfAngleDegrees, director.SweepHalfAngleDegrees, t);
                    director.SetSweepAngleDegrees(angle, rebuildImmediately: true);

                    bool inside = director.AreAllVisionSamplesInsideRoom(0.035f, out Vector2 violatingPt, out int occludedCount);
                    Assert.IsTrue(
                        inside,
                        $"监控 C1 在扫视角 {angle:0.0}° 时存在视锥顶点越出机房地面边界：{violatingPt}");
                    totalOccludedAcrossSweep += occludedCount;
                }

                Assert.Greater(totalOccludedAcrossSweep, 0, "监控 C1 视锥应与机房墙体/内部矮墙立柱发生真实截断遮挡。");
            }
            finally
            {
                if (!string.IsNullOrEmpty(previousScenePath) && !string.Equals(previousScenePath, LoginScenePath, StringComparison.OrdinalIgnoreCase))
                {
                    EditorSceneManager.OpenScene(previousScenePath, OpenSceneMode.Single);
                }
            }
        }
    }
}
