using NUnit.Framework;
using UnityEngine.InputSystem;

namespace AccessMaze.Tests
{
    [SetUpFixture]
    public sealed class InputTestEnvironment
    {
        private InputSettings.BackgroundBehavior background;
#if UNITY_EDITOR
        private InputSettings.EditorInputBehaviorInPlayMode editorBehavior;
#endif

        [OneTimeSetUp]
        public void ConfigureInput()
        {
            background = InputSystem.settings.backgroundBehavior;
            // 自动验收的虚拟键盘不依赖 Game 视图焦点，测试后恢复原始设置。
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            editorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
        }

        [OneTimeTearDown]
        public void RestoreInput()
        {
            InputSystem.settings.backgroundBehavior = background;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = editorBehavior;
#endif
        }
    }
}
