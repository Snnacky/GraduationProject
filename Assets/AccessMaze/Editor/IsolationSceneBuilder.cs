using System;
using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace AccessMaze.Editor
{
    public static class IsolationSceneBuilder
    {
        public const string ScenePath = "Assets/AccessMaze/Scenes/IsolationPrototype.unity";
        private const string Generated = "Assets/AccessMaze/Generated/Isolation";
        private static Material material;
        private static Sprite square;
        private static IsolationArtSet art;
        private static Transform world;
        private static PrototypeSession session;
        private static IsolationNetwork network;

        [MenuItem("权限迷城/打开或创建隔离作业")]
        public static void Build()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再创建隔离关卡。");
            if (File.Exists(ScenePath))
            {
                if (EditorSceneManager.GetActiveScene().path != ScenePath)
                {
                    if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                    EditorSceneManager.OpenScene(ScenePath);
                }
                ApplyDeviceCollidersToOpenScene();
                SecurityGuardBuilder.ApplyToOpenScene();
                ApplyEnvironmentToOpenScene();
                ApplyCableRoutesToOpenScene();
                EnsureBuildScene();
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            art = IsolationArtImporter.EnsureAssets();
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/AccessMaze/Generated/PrototypeSprite.mat");
            square = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/AccessMaze/Generated/White.png");
            if (material == null || square == null)
                throw new InvalidOperationException("请先创建授权原型，隔离关卡需要复用现有基础材质。");
            Directory.CreateDirectory(Generated);
            AssetDatabase.Refresh();
            PrototypeSettings settings = Configuration<PrototypeSettings>("PrototypeSettings");
            IsolationSettings isolation = Configuration<IsolationSettings>("IsolationSettings");
            PlayerCameraSettings cameraSettings = Configuration<PlayerCameraSettings>("PlayerCameraSettings");
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            world = new GameObject("隔离作业场景").transform;

            SpriteRenderer floor = SpriteObject("设施地板", world, Vector2.zero, art.Floor, new Vector2(24, 14), -20);
            floor.transform.localScale = Vector3.one;
            floor.drawMode = SpriteDrawMode.Tiled;
            floor.size = new Vector2(24, 14);
            floor.color = new Color(0.64f, 0.67f, 0.71f);
            Wall("北侧边界", new Vector2(0, 7), new Vector2(24, 0.5f));
            Wall("南侧边界", new Vector2(0, -7), new Vector2(24, 0.5f));
            Wall("西侧边界", new Vector2(-12, 0), new Vector2(0.5f, 14));
            Wall("东侧边界", new Vector2(12, 0), new Vector2(0.5f, 14));
            Wall("门禁北隔墙", new Vector2(-4, 4.1f), new Vector2(0.5f, 5.8f));
            Wall("门禁南隔墙", new Vector2(-4, -4.1f), new Vector2(0.5f, 5.8f));
            Wall("中继安全区遮挡墙", new Vector2(1, 0), new Vector2(0.5f, 6));
            SpriteObject("维护区地标", world, new Vector2(-1.5f, 0), art.Decals[3], new Vector2(2, 2), -15);
            SpriteObject("撤离方向", world, new Vector2(8.5f, -4.5f), art.Decals[1], Vector2.one, -15);
            SpriteObject("服务器机柜", world, new Vector2(-7, 5.5f), art.ServerRack, new Vector2(1.2f, 1.8f), 4);
            SpriteObject("配电柜", world, new Vector2(-10.6f, 5.2f), art.PowerCabinet, new Vector2(1.2f, 1.6f), 4);

            var systems = new GameObject("隔离作业系统");
            session = systems.AddComponent<PrototypeSession>();
            var input = systems.AddComponent<PrototypeInput>();
            var pause = systems.AddComponent<TacticalPause>();
            pause.Input = input;
            session.Settings = settings;
            session.Pause = pause;
            network = systems.AddComponent<IsolationNetwork>();
            network.Settings = isolation;
            network.Session = session;
            session.Network = network;

            GameObject player = LogicalObject("玩家", new Vector2(-10, 0));
            player.layer = 8;
            Rigidbody2D body = player.AddComponent<Rigidbody2D>();
            body.gravityScale = 0;
            body.constraints = RigidbodyConstraints2D.FreezeRotation;
            body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
            body.interpolation = RigidbodyInterpolation2D.Interpolate;
            player.AddComponent<CapsuleCollider2D>().size = new Vector2(0.55f, 0.7f);
            var motor = player.AddComponent<PlayerMotor>();
            motor.Input = input;
            motor.Settings = settings;
            motor.Pause = pause;
            session.Player = player.transform;
            PlayerVisualBuilder.Apply(player);

            var cameraObject = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener), typeof(UniversalAdditionalCameraData));
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.orthographic = true;
            camera.backgroundColor = new Color(0.025f, 0.035f, 0.06f);
            cameraObject.AddComponent<PlayerCameraFollow>().Configure(player.transform, cameraSettings);
            var light = new GameObject("Global Light 2D").AddComponent<Light2D>();
            light.lightType = Light2D.LightType.Global;
            light.intensity = 1;

            GameObject terminal = LogicalObject("维护终端", new Vector2(-10, 2));
            GameObject gateway = LogicalObject("运维网关 G", new Vector2(-9, 4.5f));
            GameObject controller = LogicalObject("安防控制器 A", new Vector2(-6.5f, 3.5f));
            GameObject relayObject = LogicalObject("网络中继 J", new Vector2(-1.5f, 1));
            GameObject data = LogicalObject("审计数据台", new Vector2(6, -0.2f));
            GameObject exit = LogicalObject("出口", new Vector2(10, -4.5f));
            session.Exit = exit.transform;

            GameObject doorObject = LogicalObject("门禁 D1", new Vector2(-4, 0));
            var barrier = doorObject.AddComponent<BoxCollider2D>();
            barrier.size = new Vector2(0.55f, 2.2f);
            var door = doorObject.AddComponent<DoorDevice>();
            door.Configure("D1", "门禁 D1");
            door.Settings = settings;
            door.PlayerBody = body;
            door.Barrier = barrier;
            door.Visual = doorObject.GetComponent<SpriteRenderer>();
            session.Door = door;

            GameObject securityObject = LogicalObject("只读摄像头 C1", new Vector2(6, 4.2f));
            var security = securityObject.AddComponent<SecurityCamera>();
            security.Configure("C1", "只读摄像头 C1");
            security.Settings = settings;
            security.Player = player.transform;
            security.Visual = securityObject.GetComponent<SpriteRenderer>();
            security.Facing = Vector2.down;
            var outline = new GameObject("摄像头视野轮廓").AddComponent<LineRenderer>();
            outline.transform.SetParent(world, false);
            outline.sharedMaterial = material;
            outline.startColor = outline.endColor = new Color(1, 0.65f, 0.18f, 0.75f);
            outline.startWidth = outline.endWidth = 0.03f;
            outline.sortingOrder = -4;
            security.VisionOutline = outline;
            var visionObject = new GameObject("摄像头视野填充", typeof(MeshFilter), typeof(MeshRenderer));
            visionObject.transform.SetParent(world, false);
            visionObject.transform.position = securityObject.transform.position;
            var visionRenderer = visionObject.GetComponent<MeshRenderer>();
            visionRenderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/AccessMaze/Generated/VisionMaterial.mat");
            visionRenderer.sortingOrder = -6;
            security.VisionFill = visionObject.GetComponent<MeshFilter>();
            session.SecurityCamera = security;

            network.Nodes = new[]
            {
                Node("G", "运维网关", gateway), Node("J", "网络中继", relayObject),
                Node("D1", "门禁 D1", doorObject, door), Node("C1", "只读摄像头", securityObject, security, true),
                Node("A", "安防控制器", controller)
            };
            network.Connections = new[] { new NetworkConnectionDefinition(0, 4), new NetworkConnectionDefinition(0, 1),
                new NetworkConnectionDefinition(1, 2), new NetworkConnectionDefinition(1, 3) };

            Presenter(gateway, IsolationVisualKind.Gateway, 0, art.Gateway[0], new Vector2(1.8f, 1));
            Presenter(relayObject, IsolationVisualKind.Relay, 1, art.Relay[0], new Vector2(1.2f, 1.2f));
            Presenter(controller, IsolationVisualKind.Controller, 4, art.Controller[0], new Vector2(1.2f, 1.5f));
            Presenter(doorObject, IsolationVisualKind.Door, 2, art.Door[0], new Vector2(0.8f, 2.6f));
            Presenter(securityObject, IsolationVisualKind.Camera, 3, art.Camera[2], new Vector2(0.9f, 1.4f));
            Presenter(terminal, IsolationVisualKind.Maintenance, -1, art.Maintenance[0], new Vector2(1.1f, 1.4f));
            Presenter(data, IsolationVisualKind.Data, -1, art.Data[0], new Vector2(1.3f, 1.4f));
            Presenter(exit, IsolationVisualKind.Exit, -1, art.Exit[0], new Vector2(1.6f, 1.6f));

            var relayInteraction = relayObject.AddComponent<NetworkRelayInteraction>();
            relayInteraction.Configure(session);
            relayInteraction.Network = network;
            var interactor = player.AddComponent<PlayerInteractor>();
            interactor.Session = session;
            interactor.Input = input;
            interactor.Settings = settings;
            interactor.MaintenanceTerminal = terminal.transform;
            interactor.DataTerminal = data.transform;
            interactor.ConfigureTargets(new InteractableTarget[] { relayInteraction });
            var hud = new GameObject("中文界面", typeof(RectTransform)).AddComponent<PrototypeHud>();
            hud.Session = session;
            hud.Interactor = interactor;
            hud.UiSprite = square;
            hud.Art = art;
            session.Hud = hud;
            PlayerInteractionBuilder.Apply(session);
            var wires = new GameObject("网络与警报表现").AddComponent<NetworkWorldPresenter>();
            wires.Network = network;
            wires.Art = art;
            wires.Material = material;
            ConfigureCableRoutes(wires);
            DoorVisualBuilder.Apply(session);

            Label("接入维护终端", new Vector2(-10, 3.1f));
            Label("中继安全区 / 按 E 切断", new Vector2(-1.5f, 2.25f));
            Label("只读摄像头 / 离线仍会监视", new Vector2(6, 5.5f));
            Label("隔离后读取审计数据", new Vector2(6, 1));
            Label("撤离出口", new Vector2(10, -5.6f));
            EnsureDeviceColliders(scene);
            Physics2D.SyncTransforms();
            SecurityGuardBuilder.Apply(session);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureBuildScene();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = systems;
        }

        [MenuItem("权限迷城/接入隔离关沿墙布线")]
        public static void ApplyCableRoutesToOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new InvalidOperationException("请在非运行模式下打开隔离作业场景，再配置沿墙布线。");
            foreach (GameObject root in scene.GetRootGameObjects())
                foreach (NetworkWorldPresenter presenter in root.GetComponentsInChildren<NetworkWorldPresenter>(true))
                    if (ConfigureCableRoutes(presenter)) EditorSceneManager.MarkSceneDirty(scene);
        }

        private static bool ConfigureCableRoutes(NetworkWorldPresenter presenter)
        {
            var routes = new List<NetworkCableRoute>(presenter.Routes ?? Array.Empty<NetworkCableRoute>());
            int originalCount = routes.Count;
            Add("G", "A", new Vector3(-9f, 6.65f), new Vector3(-6.5f, 6.65f));
            Add("G", "J", new Vector3(-9f, 6.5f), new Vector3(-3.55f, 6.5f), new Vector3(-3.55f, 1f));
            Add("J", "D1", new Vector3(-3.55f, 1f), new Vector3(-3.55f, 1.5f), new Vector3(-4f, 1.5f));
            Add("J", "C1", new Vector3(-3.4f, 1f), new Vector3(-3.4f, 6.35f), new Vector3(6f, 6.35f));
            if (routes.Count == originalCount) return false;
            Undo.RecordObject(presenter, "配置沿墙导线路径");
            presenter.Routes = routes.ToArray();
            EditorUtility.SetDirty(presenter);
            return true;

            void Add(string fromId, string toId, params Vector3[] points)
            {
                int from = Array.FindIndex(presenter.Network.Nodes, node => node.Id == fromId);
                int to = Array.FindIndex(presenter.Network.Nodes, node => node.Id == toId);
                if (from < 0 || to < 0) throw new InvalidOperationException("沿墙布线缺少对应网络节点。");
                // 重复接入只补缺失路径，保留关卡设计者调整过的拐点。
                if (routes.Exists(route => route != null && ((route.From == from && route.To == to)
                    || (route.From == to && route.To == from)))) return;
                routes.Add(new NetworkCableRoute { From = from, To = to, WallPoints = points });
            }
        }

        [MenuItem("权限迷城/接入隔离关卡美术")]
        public static void ApplyArt()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            if (EditorSceneManager.GetActiveScene().path != ScenePath) throw new InvalidOperationException("请先打开隔离作业场景。");
            IsolationArtSet sprites = IsolationArtImporter.EnsureAssets();
            var scene = EditorSceneManager.GetActiveScene();
            foreach (var root in scene.GetRootGameObjects())
            foreach (var presenter in root.GetComponentsInChildren<IsolationDevicePresenter>(true))
            {
                presenter.Art = sprites;
                Sprite[] frames;
                switch (presenter.Kind)
                {
                    case IsolationVisualKind.Gateway: frames = sprites.Gateway; break;
                    case IsolationVisualKind.Relay: frames = sprites.Relay; break;
                    case IsolationVisualKind.Controller: frames = sprites.Controller; break;
                    case IsolationVisualKind.Door: frames = sprites.Door; break;
                    case IsolationVisualKind.Camera: frames = sprites.Camera; break;
                    case IsolationVisualKind.Maintenance: frames = sprites.Maintenance; break;
                    case IsolationVisualKind.Data: frames = sprites.Data; break;
                    default: frames = sprites.Exit; break;
                }
                presenter.Visual.sprite = frames[presenter.Kind == IsolationVisualKind.Camera ? 2 : 0];
                Vector2 bounds = presenter.Visual.sprite.bounds.size;
                presenter.Visual.transform.localScale = Vector3.one * Mathf.Min(presenter.DisplaySize.x / bounds.x, presenter.DisplaySize.y / bounds.y);
                EditorUtility.SetDirty(presenter.Visual);
                EditorUtility.SetDirty(presenter.Visual.transform);
                EditorUtility.SetDirty(presenter);
            }
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var renderer in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (renderer.name == "设施地板")
                    {
                        Vector2 previousSize = renderer.size;
                        renderer.sprite = sprites.Floor;
                        renderer.size = previousSize;
                        EditorUtility.SetDirty(renderer);
                    }
                foreach (var hud in root.GetComponentsInChildren<PrototypeHud>(true)) hud.Art = sprites;
                foreach (var wires in root.GetComponentsInChildren<NetworkWorldPresenter>(true)) wires.Art = sprites;
                foreach (var owner in root.GetComponentsInChildren<PrototypeSession>(true)) DoorVisualBuilder.Apply(owner);
            }
            EnsureDeviceColliders(scene);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        [MenuItem("权限迷城/补齐隔离设备碰撞体")]
        public static void ApplyDeviceCollidersToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再补齐设备碰撞体。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath)
                throw new InvalidOperationException("请先打开隔离作业场景。");
            if (!EnsureDeviceColliders(scene)) return;
            Physics2D.SyncTransforms();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }

        private static bool EnsureDeviceColliders(Scene scene)
        {
            PrototypeSession owner = null;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                owner = root.GetComponentInChildren<PrototypeSession>(true);
                if (owner != null) break;
            }
            if (owner == null || owner.Player == null)
                throw new InvalidOperationException("底座碰撞接入需要已配置的玩家。");
            Transform feet = owner.Player.Find("PlayerVisual");
            if (feet == null) throw new InvalidOperationException("玩家缺少脚底外观锚点。");
            SpriteRenderer playerVisual = feet.GetComponent<SpriteRenderer>();
            bool changed = false;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (var presenter in root.GetComponentsInChildren<IsolationDevicePresenter>(true))
                    if (presenter.Kind != IsolationVisualKind.Door)
                        changed |= EnsureFootprint(presenter.gameObject, presenter.Visual, feet, playerVisual);
                foreach (var visual in root.GetComponentsInChildren<SpriteRenderer>(true))
                    if (visual.name == "服务器机柜" || visual.name == "配电柜")
                        changed |= EnsureFootprint(visual.gameObject, visual, feet, playerVisual);
            }
            return changed;
        }

        private static bool EnsureFootprint(GameObject ownerObject, SpriteRenderer visual,
            Transform playerFeet, SpriteRenderer playerVisual)
        {
            var depth = ownerObject.GetComponent<DeviceDepthPresenter>();
            var barrier = ownerObject.GetComponent<BoxCollider2D>();
            bool migrate = depth == null || barrier == null;
            if (barrier == null) barrier = Undo.AddComponent<BoxCollider2D>(ownerObject);
            if (migrate)
            {
                Bounds bounds = visual.bounds;
                float height = Mathf.Clamp(bounds.size.y * 0.2f, 0.12f, 0.28f);
                Vector3 center = new Vector3(bounds.center.x, bounds.min.y + bounds.size.y * 0.03f + height * 0.5f, 0f);
                Vector3 size = ownerObject.transform.InverseTransformVector(new Vector3(bounds.size.x * 0.86f, height, 0f));
                Undo.RecordObject(barrier, "将整身碰撞缩为底座碰撞");
                barrier.offset = ownerObject.transform.InverseTransformPoint(center);
                barrier.size = new Vector2(Mathf.Abs(size.x), Mathf.Abs(size.y));
                barrier.enabled = true;
                barrier.isTrigger = false;
                EditorUtility.SetDirty(barrier);
            }
            if (depth == null) depth = Undo.AddComponent<DeviceDepthPresenter>(ownerObject);
            if (!migrate && depth.Visual == visual && depth.Footprint == barrier
                && depth.PlayerFeet == playerFeet && depth.PlayerVisual == playerVisual) return false;
            // 首次接入迁移旧碰撞，之后保留 Inspector 中手工校准的底座尺寸。
            Undo.RecordObject(depth, "绑定设备脚底遮挡");
            depth.Visual = visual;
            depth.Footprint = barrier;
            depth.PlayerFeet = playerFeet;
            depth.PlayerVisual = playerVisual;
            Undo.RecordObject(visual, "调整设备遮挡排序");
            depth.RefreshDepth();
            EditorUtility.SetDirty(depth);
            EditorUtility.SetDirty(visual);
            return true;
        }

        private static T Configuration<T>(string name) where T : ScriptableObject
        {
            string path = Generated + "/" + name + ".asset";
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;
            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void EnsureBuildScene()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int index = scenes.FindIndex(item => item.path == ScenePath);
            if (index >= 0)
            {
                if (!scenes[index].enabled)
                {
                    scenes[index].enabled = true;
                    EditorBuildSettings.scenes = scenes.ToArray();
                }
                return;
            }
            scenes.Add(new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static NetworkNodeDefinition Node(string id, string title, GameObject anchor,
            AuthorizableDevice device = null, bool readOnly = false) => new NetworkNodeDefinition
            { Id = id, Title = title, Anchor = anchor.transform, Device = device, ReadOnly = readOnly };

        private static GameObject LogicalObject(string title, Vector2 position)
        {
            var result = new GameObject(title, typeof(SpriteRenderer));
            result.transform.SetParent(world, false);
            result.transform.position = position;
            var placeholder = result.GetComponent<SpriteRenderer>();
            placeholder.sprite = square;
            placeholder.sharedMaterial = material;
            placeholder.sortingOrder = title == "玩家" ? 10 : 5;
            placeholder.enabled = false;
            return result;
        }

        private static void Presenter(GameObject owner, IsolationVisualKind kind, int nodeIndex, Sprite initial, Vector2 size)
        {
            SpriteRenderer visual = SpriteObject("设备外观", owner.transform, Vector2.zero, initial, size, 5, true);
            var presenter = owner.AddComponent<IsolationDevicePresenter>();
            presenter.Session = session;
            presenter.Network = network;
            presenter.Art = art;
            presenter.Visual = visual;
            presenter.Kind = kind;
            presenter.NodeIndex = nodeIndex;
            presenter.DisplaySize = size;
            if (nodeIndex < 0) return;
            presenter.OfflineIcon = SpriteObject("离线标志", owner.transform, new Vector2(0.5f, 0.6f), art.StatusIcons[3], new Vector2(0.3f, 0.3f), 18, true);
            presenter.OfflineIcon.enabled = false;
            if (nodeIndex != 3) return;
            presenter.ReadOnlyIcon = SpriteObject("只读标志", owner.transform, new Vector2(-0.5f, 0.6f), art.StatusIcons[4], new Vector2(0.3f, 0.3f), 18, true);
        }

        private static SpriteRenderer SpriteObject(string title, Transform parent, Vector2 position, Sprite sprite,
            Vector2 size, int order, bool local = false)
        {
            var renderer = new GameObject(title, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            if (local) renderer.transform.localPosition = position;
            else renderer.transform.position = position;
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = order;
            Vector2 bounds = sprite.bounds.size;
            renderer.transform.localScale = Vector3.one * Mathf.Min(size.x / bounds.x, size.y / bounds.y);
            return renderer;
        }

        private static void Wall(string title, Vector2 position, Vector2 size)
        {
            var root = new GameObject(title);
            root.transform.SetParent(world, false);
            root.transform.position = position;
            root.layer = 9;
            root.AddComponent<BoxCollider2D>().size = size;
            ConfigureWall(root.transform, size);
        }

        [MenuItem("权限迷城/更新隔离关地板与墙壁")]
        public static void ApplyEnvironmentToOpenScene()
        {
            var scene = EditorSceneManager.GetActiveScene();
            if (EditorApplication.isPlayingOrWillChangePlaymode || scene.path != ScenePath)
                throw new InvalidOperationException("请在非运行模式下打开隔离作业场景，再更新环境外观。");
            var root = GameObject.Find("隔离作业场景");
            Transform floorNode = root != null ? root.transform.Find("设施地板") : null;
            if (floorNode == null || !floorNode.TryGetComponent(out SpriteRenderer floor))
                throw new InvalidOperationException("隔离场景缺少设施地板，无法更新环境外观。");

            art = IsolationArtImporter.EnsureAssets();
            material = AssetDatabase.LoadAssetAtPath<Material>("Assets/AccessMaze/Generated/PrototypeSprite.mat");
            Undo.RecordObjects(new Object[] { floor, floor.transform }, "更新隔离关地板");
            floor.sprite = art.Floor;
            floor.transform.localScale = Vector3.one;
            floor.drawMode = SpriteDrawMode.Tiled;
            floor.size = new Vector2(24, 14);
            floor.color = new Color(0.64f, 0.67f, 0.71f);
            // 只更新世界根节点下的实体墙，保留门框、设备和所有碰撞配置。
            foreach (Transform child in root.transform)
                if (child.gameObject.layer == 9 && child.TryGetComponent(out BoxCollider2D collider))
                    ConfigureWall(child, collider.size);
            EditorSceneManager.MarkSceneDirty(scene);
        }

        private static void ConfigureWall(Transform root, Vector2 size)
        {
            bool horizontal = size.x > size.y;
            SpriteRenderer[] existing = root.GetComponentsInChildren<SpriteRenderer>(true);
            SpriteRenderer wall = existing.Length > 0 ? existing[0] : null;
            if (wall == null)
            {
                var visual = new GameObject("连续墙体", typeof(SpriteRenderer));
                Undo.RegisterCreatedObjectUndo(visual, "创建连续墙体");
                visual.transform.SetParent(root, false);
                wall = visual.GetComponent<SpriteRenderer>();
            }
            Undo.RecordObjects(new Object[] { wall, wall.transform, wall.gameObject }, "更新连续墙体");
            wall.name = "连续墙体";
            wall.transform.localPosition = Vector3.zero;
            wall.transform.localRotation = horizontal ? Quaternion.identity : Quaternion.Euler(0, 0, 90);
            wall.sprite = art.Walls[0];
            wall.sharedMaterial = material;
            wall.color = Color.white;
            wall.sortingOrder = 3;
            // 两个方向共用墙体截面，让侧面沿墙长方向连续，九宫格保留端部厚度。
            wall.drawMode = SpriteDrawMode.Sliced;
            wall.size = new Vector2((horizontal ? size.x : size.y) + 0.1f, 0.6f);
            wall.transform.localScale = Vector3.one;
            wall.enabled = true;
            for (int i = 1; i < existing.Length; i++)
                Undo.DestroyObjectImmediate(existing[i].gameObject);
        }

        private static void Label(string caption, Vector2 position)
        {
            var go = new GameObject(caption, typeof(TextMesh), typeof(WorldLabel));
            go.transform.SetParent(world, false);
            go.transform.position = position;
            go.transform.localScale = Vector3.one * 0.045f;
            TextMesh text = go.GetComponent<TextMesh>();
            text.text = caption;
            text.fontSize = 40;
            text.characterSize = 1.2f;
            text.anchor = TextAnchor.MiddleCenter;
            text.color = new Color(0.68f, 0.9f, 0.93f);
            go.GetComponent<MeshRenderer>().sortingOrder = 20;
            go.GetComponent<WorldLabel>().Caption = caption;
        }
    }
}
