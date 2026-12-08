using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class PlayerVisualBuilder
    {
        public const string ArtRoot = "Assets/AccessMaze/Art/Characters/Player";
        public const string AnimationRoot = "Assets/AccessMaze/Generated/Player";
        public const string ControllerPath = AnimationRoot + "/Player.controller";
        private static readonly string[] Directions =
            { "Down", "Left", "Right", "Up", "DownLeft", "DownRight", "UpLeft", "UpRight" };
        private static readonly int[] MovingColumns = { 1, 2, 3, 2, 1 };

        [MenuItem("权限迷城/接入主角帧动画")]
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再接入角色素材。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != PrototypeSceneBuilder.ScenePath)
                throw new InvalidOperationException("请先打开授权原型场景。");
            var session = UnityEngine.Object.FindFirstObjectByType<PrototypeSession>();
            if (session == null || session.Player == null)
                throw new InvalidOperationException("场景中未找到已配置的玩家。");
            Apply(session.Player.gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static void Apply(GameObject player, bool recordUndo = true)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("运行时不能修改角色资源。");
            AnimatorController controller = EnsureAssets();
            var motor = player.GetComponent<PlayerMotor>();
            var collider = player.GetComponent<CapsuleCollider2D>();
            var placeholder = player.GetComponent<SpriteRenderer>();
            if (motor == null || collider == null)
                throw new InvalidOperationException("玩家缺少移动组件或胶囊碰撞体。");

            // 将占位块缩放换算到碰撞体，避免贴图比例影响物理通道。
            Record(player.transform, "接入角色动画", recordUndo);
            Record(collider, "保持玩家碰撞尺寸", recordUndo);
            Vector3 scale = player.transform.localScale;
            collider.size = Vector2.Scale(collider.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
            collider.offset = Vector2.Scale(collider.offset, new Vector2(scale.x, scale.y));
            player.transform.localScale = Vector3.one;

            Transform existing = player.transform.Find("PlayerVisual");
            GameObject visualObject;
            if (existing == null)
            {
                visualObject = new GameObject("PlayerVisual");
                if (recordUndo) Undo.RegisterCreatedObjectUndo(visualObject, "创建角色外观");
                visualObject.transform.SetParent(player.transform, false);
            }
            else visualObject = existing.gameObject;
            Record(visualObject.transform, "对齐角色脚底", recordUndo);
            visualObject.transform.localPosition = new Vector3(collider.offset.x, collider.offset.y - collider.size.y * 0.5f, 0f);
            visualObject.transform.localRotation = Quaternion.identity;
            visualObject.transform.localScale = Vector3.one;
            var visual = visualObject.GetComponent<SpriteRenderer>();
            if (visual == null) visual = AddComponent<SpriteRenderer>(visualObject, recordUndo);
            Record(visual, "设置角色贴图", recordUndo);
            visual.color = Color.white;
            visual.sprite = FindSprite(ArtRoot + "/player_walk.png", "Walk_Down_0");
            if (placeholder != null)
            {
                visual.sharedMaterial = placeholder.sharedMaterial;
                visual.sortingLayerID = placeholder.sortingLayerID;
                visual.sortingOrder = placeholder.sortingOrder;
                Record(placeholder, "隐藏占位块", recordUndo);
                placeholder.enabled = false;
            }
            var animator = visualObject.GetComponent<Animator>();
            if (animator == null) animator = AddComponent<Animator>(visualObject, recordUndo);
            Record(animator, "配置主角动画", recordUndo);
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.updateMode = AnimatorUpdateMode.Normal;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var presenter = player.GetComponent<PlayerAnimationPresenter>();
            if (presenter == null) presenter = AddComponent<PlayerAnimationPresenter>(player, recordUndo);
            Record(presenter, "连接移动状态与动画", recordUndo);
            presenter.Configure(motor, animator);
            EditorUtility.SetDirty(presenter);
        }

        private static void Record(UnityEngine.Object target, string title, bool enabled)
        {
            if (enabled) Undo.RecordObject(target, title);
        }

        private static T AddComponent<T>(GameObject target, bool recordUndo) where T : Component
            => recordUndo ? Undo.AddComponent<T>(target) : target.AddComponent<T>();

        public static AnimatorController EnsureAssets()
        {
            // 先检查全部源图，避免素材不完整时只更新了部分资源。
            string[] sheets = { "player_walk.png", "player_crouch.png",
                "player_walk_diagonal.png", "player_crouch_diagonal.png" };
            foreach (string sheet in sheets)
                if (!File.Exists(ArtRoot + "/" + sheet))
                    throw new FileNotFoundException("缺少角色源图，请复制素材后重新接入。", ArtRoot + "/" + sheet);
            ImportSheet(ArtRoot + "/player_walk.png", "Walk", 0);
            ImportSheet(ArtRoot + "/player_crouch.png", "Sneak", 0);
            ImportSheet(ArtRoot + "/player_walk_diagonal.png", "Walk", 4);
            ImportSheet(ArtRoot + "/player_crouch_diagonal.png", "Sneak", 4);
            Directory.CreateDirectory(AnimationRoot);
            AssetDatabase.Refresh();
            int directionCount = Directions.Length;
            var clips = new AnimationClip[4 * directionCount];
            for (int direction = 0; direction < directionCount; direction++)
            {
                clips[direction] = EnsureClip("Idle", "Walk", direction, false, 8f);
                clips[directionCount + direction] = EnsureClip("Walk", "Walk", direction, true, 8f);
                clips[2 * directionCount + direction] = EnsureClip("SneakIdle", "Sneak", direction, false, 6f);
                clips[3 * directionCount + direction] = EnsureClip("Sneak", "Sneak", direction, true, 6f);
            }
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            EnsureParameter(controller, "IsMoving", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "IsSneaking", AnimatorControllerParameterType.Bool);
            EnsureParameter(controller, "Facing", AnimatorControllerParameterType.Int);
            AnimatorStateMachine machine = controller.layers[0].stateMachine;
            for (int group = 0; group < 4; group++)
            {
                for (int direction = 0; direction < directionCount; direction++)
                {
                    AnimationClip clip = clips[group * directionCount + direction];
                    AnimatorState state = machine.states.FirstOrDefault(item => item.state.name == clip.name).state;
                    if (state == null)
                        state = machine.AddState(clip.name, new Vector3(300f + direction * 230f, group * 100f));
                    state.motion = clip;
                    state.writeDefaultValues = false;
                    // 原地补齐控制器，保留原有状态、转场和资源标识。
                    if (group == 0 && direction == 0) machine.defaultState = state;
                    if (machine.anyStateTransitions.Any(item => item.destinationState == state)) continue;
                    AnimatorStateTransition transition = machine.AddAnyStateTransition(state);
                    transition.hasExitTime = false;
                    transition.duration = 0f;
                    transition.canTransitionToSelf = false;
                    transition.AddCondition(group % 2 == 1 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "IsMoving");
                    transition.AddCondition(group >= 2 ? AnimatorConditionMode.If : AnimatorConditionMode.IfNot, 0f, "IsSneaking");
                    transition.AddCondition(AnimatorConditionMode.Equals, direction, "Facing");
                }
            }
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            return controller;
        }

        private static void EnsureParameter(AnimatorController controller, string name, AnimatorControllerParameterType type)
        {
            AnimatorControllerParameter parameter = controller.parameters.FirstOrDefault(item => item.name == name);
            if (parameter == null) controller.AddParameter(name, type);
            else if (parameter.type != type)
                throw new InvalidDataException("动画参数类型不匹配：" + name);
        }

        private static void ImportSheet(string path, string prefix, int firstDirection)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("缺少角色源图，请复制素材后重新接入。", path);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Multiple;
            importer.spritePixelsPerUnit = 256f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.maxTextureSize = 2048;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.isReadable = false;
            importer.SaveAndReimport();

            var factories = new SpriteDataProviderFactories();
            factories.Init();
            ISpriteEditorDataProvider provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            SpriteRect[] existing = provider.GetSpriteRects();
            bool complete = existing.Length == 16;
            for (int row = 0; row < 4 && complete; row++)
                for (int col = 0; col < 4; col++)
                    complete &= existing.Any(rect => rect.name == prefix + "_" + Directions[firstDirection + row] + "_" + col);
            // 已校准的裁切与轴心由美术维护，普通接入不覆盖手工调整。
            if (complete) return;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!ImageConversion.LoadImage(texture, File.ReadAllBytes(path)))
                    throw new InvalidDataException("角色 PNG 解码失败：" + path);
                Color32[] pixels = texture.GetPixels32();
                var rectangles = new SpriteRect[16];
                var pairs = new List<SpriteNameFileIdPair>(16);
                for (int row = 0; row < 4; row++)
                {
                    for (int col = 0; col < 4; col++)
                    {
                        string name = prefix + "_" + Directions[firstDirection + row] + "_" + col;
                        RectInt cell = new RectInt(col * texture.width / 4, (3 - row) * texture.height / 4,
                            (col + 1) * texture.width / 4 - col * texture.width / 4,
                            (4 - row) * texture.height / 4 - (3 - row) * texture.height / 4);
                        SpriteRect previous = Array.Find(existing, item => item.name == name);
                        SpriteRect sprite = Slice(pixels, texture.width, cell);
                        sprite.name = name;
                        sprite.spriteID = previous == null ? GUID.Generate() : previous.spriteID;
                        rectangles[row * 4 + col] = sprite;
                        pairs.Add(new SpriteNameFileIdPair(name, sprite.spriteID));
                    }
                }
                provider.SetSpriteRects(rectangles);
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(pairs);
                provider.Apply();
                importer.SaveAndReimport();
            }
            finally { UnityEngine.Object.DestroyImmediate(texture); }
        }

        private static SpriteRect Slice(Color32[] pixels, int width, RectInt cell)
        {
            int minX = cell.xMax, minY = cell.yMax, maxX = -1, maxY = -1;
            for (int y = cell.yMin; y < cell.yMax; y++)
                for (int x = cell.xMin; x < cell.xMax; x++)
                    if (pixels[y * width + x].a >= 32)
                    {
                        minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                        minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
                    }
            if (maxX < 0) throw new InvalidDataException("角色图集中包含空帧。");
            // 取双腿和脚部的水平中心，留出透明边缘，统一接地位置。
            int footMin = maxX, footMax = minX;
            int bandTop = minY + Mathf.Max(1, (maxY - minY) / 3);
            for (int y = minY; y <= bandTop; y++)
                for (int x = minX; x <= maxX; x++)
                    if (pixels[y * width + x].a >= 32)
                    { footMin = Mathf.Min(footMin, x); footMax = Mathf.Max(footMax, x); }
            float anchorX = (footMin + footMax + 1) * 0.5f;
            int left = Mathf.Max(cell.xMin, minX - 2), bottom = Mathf.Max(cell.yMin, minY - 2);
            int right = Mathf.Min(cell.xMax, maxX + 3), top = Mathf.Min(cell.yMax, maxY + 3);
            var rect = new Rect(left, bottom, right - left, top - bottom);
            return new SpriteRect
            {
                rect = rect,
                alignment = SpriteAlignment.Custom,
                pivot = new Vector2((anchorX - left) / rect.width, (minY - bottom) / rect.height)
            };
        }

        private static AnimationClip EnsureClip(string state, string sheet, int direction, bool moving, float fps)
        {
            string name = state + "_" + Directions[direction];
            string path = AnimationRoot + "/" + name + ".anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            if (clip != null) return clip;
            clip = new AnimationClip { name = name, frameRate = fps };
            int count = moving ? MovingColumns.Length : 2;
            var frames = new ObjectReferenceKeyframe[count];
            string sheetPath = ArtRoot + (sheet == "Walk" ? "/player_walk" : "/player_crouch")
                + (direction >= 4 ? "_diagonal.png" : ".png");
            for (int i = 0; i < count; i++)
                frames[i] = new ObjectReferenceKeyframe
                {
                    time = i / fps,
                    value = FindSprite(sheetPath, sheet + "_" + Directions[direction] + "_" + (moving ? MovingColumns[i] : 0))
                };
            AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), frames);
            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);
            AssetDatabase.CreateAsset(clip, path);
            return clip;
        }

        private static Sprite FindSprite(string path, string name)
        {
            Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault(item => item.name == name);
            if (sprite == null) throw new InvalidDataException("未找到角色切片：" + name);
            return sprite;
        }
    }
}
