using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace AccessMaze.Editor
{
    public static class PrototypeSceneBuilder
    {
        public const string ScenePath = "Assets/AccessMaze/Scenes/AuthorizationPrototype.unity";
        private const string Root = "Assets/AccessMaze";
        private static Sprite square;
        private static Material spriteMaterial;
        private static Transform world;

        [MenuItem("权限迷城/打开或创建授权灰盒")]
        public static void Build()
        {
            if (File.Exists(ScenePath))
            {
                EditorSceneManager.OpenScene(ScenePath);
                PlayerVisualBuilder.ApplyToOpenScene();
                PlayerCameraBuilder.ApplyToOpenScene();
                PlayerInteractionBuilder.ApplyToOpenScene();
                SecurityGuardBuilder.ApplyToOpenScene();
                return;
            }
            Directory.CreateDirectory(Root + "/Scenes");
            Directory.CreateDirectory(Root + "/Generated");
            AssetDatabase.Refresh();
            CreateAssets();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject("灰盒场景").transform;
            var config = ScriptableObject.CreateInstance<PrototypeSettings>();
            AssetDatabase.CreateAsset(config, Root + "/Generated/PrototypeSettings.asset");

            var cameraGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData));
            cameraGo.tag = "MainCamera";
            cameraGo.transform.position = new Vector3(0f, 0f, -10f);
            Camera mainCamera = cameraGo.GetComponent<Camera>();
            mainCamera.orthographic = true;
            mainCamera.orthographicSize = 4.5f;
            mainCamera.clearFlags = CameraClearFlags.SolidColor;
            mainCamera.backgroundColor = new Color(0.018f, 0.03f, 0.045f);
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1f;

            Rect("设施地板", Vector2.zero, new Vector2(24f, 14f), new Color(0.08f, 0.12f, 0.15f), -20);
            for (int x = -11; x <= 11; x++)
                Rect("地板竖线", new Vector2(x, 0f), new Vector2(0.018f, 13.5f), new Color(0.11f, 0.16f, 0.19f), -19);
            for (int y = -6; y <= 6; y++)
                Rect("地板横线", new Vector2(0f, y), new Vector2(23.5f, 0.018f), new Color(0.11f, 0.16f, 0.19f), -19);

            Wall("北侧边界", new Vector2(0f, 7f), new Vector2(24f, 0.4f));
            Wall("南侧边界", new Vector2(0f, -7f), new Vector2(24f, 0.4f));
            Wall("西侧边界", new Vector2(-12f, 0f), new Vector2(0.4f, 14f));
            Wall("东侧边界", new Vector2(12f, 0f), new Vector2(0.4f, 14f));
            Wall("入口隔墙北", new Vector2(-7f, 4.75f), new Vector2(0.4f, 4.5f));
            Wall("入口隔墙南", new Vector2(-7f, -3.75f), new Vector2(0.4f, 6.5f));
            Wall("走廊北墙", new Vector2(-2.25f, 2.5f), new Vector2(9.5f, 0.45f));
            Wall("走廊南墙", new Vector2(-4f, -0.5f), new Vector2(6f, 0.45f));
            Wall("走廊尽头", new Vector2(2.5f, 1f), new Vector2(0.45f, 3f));
            Wall("安全区遮挡墙", new Vector2(6.5f, -0.5f), new Vector2(11f, 0.45f));
            Wall("门框北", new Vector2(5f, -1f), new Vector2(0.5f, 1f));
            Wall("门框南", new Vector2(5f, -5.25f), new Vector2(0.5f, 3.5f));
            Rect("封闭维护区", new Vector2(2.2f, 4.8f), new Vector2(17.4f, 3.4f), new Color(0.045f, 0.075f, 0.095f), -18);
            Rect("安全凹室标识", new Vector2(1.1f, -2.4f), new Vector2(3.6f, 2.5f), new Color(0.065f, 0.25f, 0.23f), -18);
            Label("封闭维护区 / 无通路", new Vector2(1.5f, 4.8f), 0.07f, new Color(0.28f, 0.39f, 0.43f));
            Label("安全凹室", new Vector2(1f, -3.9f), 0.065f, new Color(0.35f, 0.9f, 0.77f));
            Label("监控走廊", new Vector2(-3.5f, 3.25f), 0.065f, new Color(1f, 0.7f, 0.35f));
            Label("01  接入", new Vector2(-9.6f, 4.4f), 0.07f, Color.cyan);
            Label("02  通过", new Vector2(-4f, -1.5f), 0.07f, new Color(1f, 0.7f, 0.35f));
            Label("03  换权", new Vector2(2.4f, -5f), 0.07f, Color.cyan);
            Label("04  读取与撤离", new Vector2(8.4f, -6f), 0.06f, new Color(0.4f, 0.9f, 0.7f));

            var systems = new GameObject("关卡系统");
            var session = systems.AddComponent<PrototypeSession>();
            var input = systems.AddComponent<PrototypeInput>();
            var pause = systems.AddComponent<TacticalPause>();
            pause.Input = input;
            session.Settings = config;
            session.Pause = pause;

            GameObject player = Rect("玩家", new Vector2(-10f, 1f), new Vector2(0.55f, 0.7f), new Color(0.9f, 0.97f, 1f), 10);
            player.layer = 8;
            Rigidbody2D body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0f;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            var playerCollider = player.AddComponent<CapsuleCollider2D>();
            playerCollider.size = Vector2.one;
            var motor = player.AddComponent<PlayerMotor>();
            motor.Input = input;
            motor.Settings = config;
            motor.Pause = pause;
            session.Player = player.transform;

            GameObject terminal = Rect("维护终端", new Vector2(-10f, 3f), new Vector2(0.9f, 0.85f), new Color(0.2f, 0.8f, 0.85f), 5);
            Label("维护终端", new Vector2(-10f, 3.85f), 0.055f, Color.cyan);
            GameObject data = Rect("数据台", new Vector2(8.2f, -2.2f), new Vector2(0.9f, 0.9f), new Color(0.95f, 0.72f, 0.25f), 5);
            Label("审计数据", new Vector2(8.2f, -1.35f), 0.055f, new Color(1f, 0.8f, 0.4f));
            GameObject exit = Rect("出口", new Vector2(10.3f, -4.8f), new Vector2(1.4f, 1.4f), new Color(0.12f, 0.65f, 0.4f), 5);
            Label("出口", new Vector2(10.3f, -4.8f), 0.065f, Color.white);
            session.Exit = exit.transform;

            GameObject doorObject = Rect("门禁 D1", new Vector2(5f, -2.5f), new Vector2(0.45f, 2f), new Color(0.2f, 0.65f, 0.8f), 5);
            BoxCollider2D barrier = doorObject.AddComponent<BoxCollider2D>();
            barrier.size = Vector2.one;
            var door = doorObject.AddComponent<DoorDevice>();
            door.Configure("D1", "门禁 D1");
            door.Settings = config;
            door.Visual = doorObject.GetComponent<SpriteRenderer>();
            door.Barrier = barrier;
            door.PlayerBody = body;
            session.Door = door;
            Label("门禁 D1", new Vector2(5f, -0.2f), 0.055f, Color.cyan);

            GameObject cameraObject = Rect("摄像头 C1", new Vector2(0.5f, 1.5f), new Vector2(0.7f, 0.55f), new Color(1f, 0.6f, 0.22f), 5);
            var securityCamera = cameraObject.AddComponent<SecurityCamera>();
            securityCamera.Configure("C1", "摄像头 C1");
            securityCamera.Settings = config;
            securityCamera.Player = player.transform;
            securityCamera.Visual = cameraObject.GetComponent<SpriteRenderer>();
            securityCamera.Facing = Vector2.left;
            var outline = new GameObject("视野轮廓").AddComponent<LineRenderer>();
            outline.transform.SetParent(world, false);
            outline.sharedMaterial = spriteMaterial;
            outline.startColor = outline.endColor = new Color(1f, 0.65f, 0.25f, 0.7f);
            outline.startWidth = outline.endWidth = 0.035f;
            outline.sortingOrder = -8;
            securityCamera.VisionOutline = outline;
            var fill = new GameObject("视野填充", typeof(MeshFilter), typeof(MeshRenderer));
            fill.transform.SetParent(world, false);
            fill.transform.position = cameraObject.transform.position;
            var fillRenderer = fill.GetComponent<MeshRenderer>();
            var visionMaterial = new Material(spriteMaterial) { color = new Color(1f, 0.55f, 0.15f, 0.12f) };
            AssetDatabase.CreateAsset(visionMaterial, Root + "/Generated/VisionMaterial.mat");
            fillRenderer.sharedMaterial = visionMaterial;
            fillRenderer.sortingOrder = -9;
            securityCamera.VisionFill = fill.GetComponent<MeshFilter>();
            session.SecurityCamera = securityCamera;
            Label("摄像头 C1", new Vector2(0.4f, 2.15f), 0.05f, new Color(1f, 0.75f, 0.4f));

            var interactor = player.AddComponent<PlayerInteractor>();
            interactor.Session = session;
            interactor.Input = input;
            interactor.Settings = config;
            interactor.MaintenanceTerminal = terminal.transform;
            interactor.DataTerminal = data.transform;
            var hud = new GameObject("中文界面", typeof(RectTransform)).AddComponent<PrototypeHud>();
            hud.Session = session;
            hud.Interactor = interactor;
            hud.UiSprite = square;
            session.Hud = hud;

            PlayerVisualBuilder.Apply(player);
            PlayerCameraBuilder.Apply(mainCamera, player.transform);
            PlayerInteractionBuilder.Apply(session);
            SecurityGuardBuilder.Apply(session);
            Physics2D.SyncTransforms();
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = systems;
            if (SceneView.lastActiveSceneView != null)
            {
                SceneView.lastActiveSceneView.in2DMode = true;
                SceneView.lastActiveSceneView.LookAt(Vector3.zero, Quaternion.identity, 15f);
            }
        }

        private static void CreateAssets()
        {
            string path = Root + "/Generated/White.png";
            var texture = new Texture2D(8, 8);
            var pixels = new Color[64];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
            texture.SetPixels(pixels);
            texture.Apply();
            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.spritePixelsPerUnit = 8f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            square = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) throw new System.InvalidOperationException("未找到 URP 2D 非光照着色器");
            spriteMaterial = new Material(shader);
            AssetDatabase.CreateAsset(spriteMaterial, Root + "/Generated/PrototypeSprite.mat");
        }

        private static GameObject Rect(string title, Vector2 position, Vector2 size, Color color, int order)
        {
            var go = new GameObject(title, typeof(SpriteRenderer));
            go.transform.SetParent(world, false);
            go.transform.position = position;
            go.transform.localScale = size;
            SpriteRenderer visual = go.GetComponent<SpriteRenderer>();
            visual.sprite = square;
            visual.sharedMaterial = spriteMaterial;
            visual.color = color;
            visual.sortingOrder = order;
            return go;
        }

        private static void Wall(string title, Vector2 position, Vector2 size)
        {
            GameObject go = Rect(title, position, size, new Color(0.22f, 0.3f, 0.34f), 2);
            go.layer = 9;
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
        }

        private static void Label(string caption, Vector2 position, float scale, Color color)
        {
            var go = new GameObject(caption, typeof(TextMesh), typeof(WorldLabel));
            go.transform.SetParent(world, false);
            go.transform.position = new Vector3(position.x, position.y, -0.2f);
            go.transform.localScale = Vector3.one * scale;
            TextMesh text = go.GetComponent<TextMesh>();
            text.text = caption;
            text.fontSize = 40;
            text.characterSize = 1.2f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = color;
            go.GetComponent<MeshRenderer>().sortingOrder = 12;
            go.GetComponent<WorldLabel>().Caption = caption;
        }
    }
}
