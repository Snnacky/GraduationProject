using System.Linq;
using AccessMaze.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace AccessMaze.Tests
{
    public sealed class PlayerVisualAssetTests
    {
        [TestCase("player_walk.png", "Walk")]
        [TestCase("player_crouch.png", "Sneak")]
        [TestCase("player_walk_diagonal.png", "Walk")]
        [TestCase("player_crouch_diagonal.png", "Sneak")]
        public void 图集包含四方向有效切片且保留原始分辨率(string file, string prefix)
        {
            string path = PlayerVisualBuilder.ArtRoot + "/" + file;
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            Assert.That(importer, Is.Not.Null);
            Assert.That(importer.spritePixelsPerUnit, Is.EqualTo(256f));
            Assert.That(importer.filterMode, Is.EqualTo(FilterMode.Point));
            Assert.That(importer.textureCompression, Is.EqualTo(TextureImporterCompression.Uncompressed));
            Assert.That(importer.mipmapEnabled, Is.False);
            Assert.That(importer.isReadable, Is.False);
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!file.Contains("diagonal"))
            {
                Assert.That(texture.width, Is.EqualTo(1254));
                Assert.That(texture.height, Is.EqualTo(1254));
            }
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Assert.That(sprites.Length, Is.EqualTo(16));
            string[] directions = file.Contains("diagonal")
                ? new[] { "DownLeft", "DownRight", "UpLeft", "UpRight" }
                : new[] { "Down", "Left", "Right", "Up" };
            Assert.That(sprites.Select(sprite => sprite.name), Is.EquivalentTo(
                directions.SelectMany(direction => Enumerable.Range(0, 4)
                    .Select(column => prefix + "_" + direction + "_" + column))));
            foreach (Sprite sprite in sprites)
            {
                Assert.That(sprite.name, Does.StartWith(prefix + "_"));
                Assert.That(sprite.rect.width, Is.GreaterThan(30f));
                Assert.That(sprite.rect.height, Is.GreaterThan(100f));
                Assert.That(sprite.pivot.x, Is.InRange(0f, sprite.rect.width));
                Assert.That(sprite.pivot.y, Is.InRange(0f, 3f));
            }
        }

        [Test]
        public void 控制器包含三十二状态且动画只驱动离散贴图()
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerVisualBuilder.ControllerPath);
            Assert.That(controller, Is.Not.Null);
            var machine = controller.layers[0].stateMachine;
            Assert.That(machine.states.Length, Is.EqualTo(32));
            Assert.That(machine.anyStateTransitions.Length, Is.EqualTo(32));
            Assert.That(machine.states.Select(item => item.state.name).Distinct().Count(), Is.EqualTo(32));
            Assert.That(machine.defaultState.name, Is.EqualTo("Idle_Down"));
            foreach (AnimatorStateTransition transition in machine.anyStateTransitions)
            {
                Assert.That(transition.hasExitTime, Is.False);
                Assert.That(transition.canTransitionToSelf, Is.False);
                Assert.That(transition.duration, Is.Zero);
                Assert.That(transition.conditions.Length, Is.EqualTo(3));
            }
            foreach (ChildAnimatorState state in machine.states)
            {
                var clip = (AnimationClip)state.state.motion;
                Assert.That(AnimationUtility.GetCurveBindings(clip), Is.Empty);
                var bindings = AnimationUtility.GetObjectReferenceCurveBindings(clip);
                Assert.That(bindings.Length, Is.EqualTo(1));
                Assert.That(bindings[0].propertyName, Is.EqualTo("m_Sprite"));
                var frames = AnimationUtility.GetObjectReferenceCurve(clip, bindings[0]);
                Assert.That(frames.All(frame => frame.value is Sprite), Is.True);
                Assert.That(AnimationUtility.GetAnimationClipSettings(clip).loopTime, Is.True);
                bool moving = clip.name.StartsWith("Walk_") || clip.name.StartsWith("Sneak_");
                Assert.That(frames.Select(frame => frame.value.name.Split('_').Last()),
                    Is.EqualTo(moving ? new[] { "1", "2", "3", "2", "1" } : new[] { "0", "0" }));
                Assert.That(clip.frameRate, Is.EqualTo(clip.name.StartsWith("Sneak") ? 6f : 8f));
            }
        }

        [Test]
        public void 重复接入不重复组件且切片与动画标识稳定()
        {
            string sheet = PlayerVisualBuilder.ArtRoot + "/player_walk.png";
            var before = AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>()
                .ToDictionary(sprite => sprite.name, GlobalObjectId.GetGlobalObjectIdSlow);
            string sneakSheet = PlayerVisualBuilder.ArtRoot + "/player_crouch.png";
            var sneakBefore = AssetDatabase.LoadAllAssetsAtPath(sneakSheet).OfType<Sprite>()
                .ToDictionary(sprite => sprite.name, GlobalObjectId.GetGlobalObjectIdSlow);
            string[] diagonalSheets = { "/player_walk_diagonal.png", "/player_crouch_diagonal.png" };
            var diagonalBefore = diagonalSheets.SelectMany(file =>
                AssetDatabase.LoadAllAssetsAtPath(PlayerVisualBuilder.ArtRoot + file).OfType<Sprite>())
                .ToDictionary(sprite => sprite.name, GlobalObjectId.GetGlobalObjectIdSlow);
            var clipIds = AssetDatabase.FindAssets("t:AnimationClip", new[] { PlayerVisualBuilder.AnimationRoot })
                .ToDictionary(guid => guid, guid => AssetDatabase.GUIDToAssetPath(guid));
            string controllerGuid = AssetDatabase.AssetPathToGUID(PlayerVisualBuilder.ControllerPath);
            var previewScene = EditorSceneManager.NewPreviewScene();
            var player = new GameObject("测试玩家", typeof(SpriteRenderer), typeof(Rigidbody2D), typeof(CapsuleCollider2D), typeof(PlayerMotor))
            { hideFlags = HideFlags.HideAndDontSave };
            SceneManager.MoveGameObjectToScene(player, previewScene);
            try
            {
                player.transform.localScale = new Vector3(0.55f, 0.7f, 0f);
                player.GetComponent<CapsuleCollider2D>().size = Vector2.one;
                PlayerVisualBuilder.Apply(player, false);
                PlayerVisualBuilder.Apply(player, false);
                Assert.That(player.GetComponentsInChildren<Animator>().Length, Is.EqualTo(1));
                Assert.That(player.GetComponents<PlayerAnimationPresenter>().Length, Is.EqualTo(1));
                Assert.That(player.transform.childCount, Is.EqualTo(1));
                Assert.That(player.GetComponent<CapsuleCollider2D>().size, Is.EqualTo(new Vector2(0.55f, 0.7f)));
                Assert.That(player.transform.GetChild(0).localPosition.y, Is.EqualTo(-0.35f));
                Assert.That(AssetDatabase.AssetPathToGUID(PlayerVisualBuilder.ControllerPath), Is.EqualTo(controllerGuid));
                var machine = AssetDatabase.LoadAssetAtPath<AnimatorController>(PlayerVisualBuilder.ControllerPath)
                    .layers[0].stateMachine;
                Assert.That(machine.states.Length, Is.EqualTo(32));
                Assert.That(machine.anyStateTransitions.Length, Is.EqualTo(32));
                foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(sheet).OfType<Sprite>())
                    Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(sprite), Is.EqualTo(before[sprite.name]));
                foreach (Sprite sprite in AssetDatabase.LoadAllAssetsAtPath(sneakSheet).OfType<Sprite>())
                    Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(sprite), Is.EqualTo(sneakBefore[sprite.name]));
                foreach (var pair in clipIds)
                    Assert.That(AssetDatabase.AssetPathToGUID(pair.Value), Is.EqualTo(pair.Key));
                foreach (Sprite sprite in diagonalSheets.SelectMany(file =>
                    AssetDatabase.LoadAllAssetsAtPath(PlayerVisualBuilder.ArtRoot + file).OfType<Sprite>()))
                    Assert.That(GlobalObjectId.GetGlobalObjectIdSlow(sprite), Is.EqualTo(diagonalBefore[sprite.name]));
            }
            finally
            {
                Object.DestroyImmediate(player);
                EditorSceneManager.ClosePreviewScene(previewScene);
            }
        }
    }
}
