using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Tilemaps;

namespace AccessMaze.Tests
{
    public sealed class CameraVisionTests
    {
        private GameObject root;
        private VisionConeSettings settings;
        private Material material;
        private PrototypeSettings prototypeSettings;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (settings != null) Object.DestroyImmediate(settings);
            if (material != null) Object.DestroyImmediate(material);
            if (prototypeSettings != null) Object.DestroyImmediate(prototypeSettings);
        }

        [Test]
        public void Coverage_OriginatesAtGroundPivotAndProjectsTwoToOneSector()
        {
            ProjectedVisionCone vision = CreateVision();
            Vector3[] points = vision.GetComponent<MeshFilter>().sharedMesh.vertices;

            Assert.That(points.Length, Is.GreaterThan(32), "实时可见多边形应具有足够射线精度。");
            Assert.That(points[0].magnitude, Is.LessThan(0.0001f), "扇形顶点必须与地面射线原点重合，避免阴影区漏光。");
            Assert.That(Vector3.Distance(points[1], points[points.Length - 1]), Is.GreaterThan(0.5f),
                "监控视野应为展开的真实扇形，而不是远端折叠的闭合椭圆。");

            float previousAngle = float.NegativeInfinity;
            for (int i = 1; i < points.Length; i++)
            {
                Vector2 ground = VisionConeMath.ToGroundSpace(points[i], settings.GroundScaleY);
                Assert.That(ground.magnitude, Is.EqualTo(settings.ViewDistance).Within(0.002f));
                float angle = Mathf.Atan2(ground.y, ground.x);
                Assert.That(angle, Is.GreaterThanOrEqualTo(previousAngle - 0.0001f), "可见多边形外沿应按角度单调递增。");
                previousAngle = angle;
            }
        }

        [Test]
        public void Coverage_InteriorObstacleCastsShadowAndHidesTarget()
        {
            ProjectedVisionCone vision = CreateVision();
            Vector2 origin = vision.WorldOrigin;
            Vector2 seDir = VisionConeMath.ToWorldSpace(new Vector2(1f, -1f).normalized, settings.GroundScaleY).normalized;

            // 在光束中央放置障碍物（模拟数据台/机柜）
            GameObject obstacle = new GameObject("测试机柜", typeof(BoxCollider2D));
            obstacle.transform.SetParent(root.transform, false);
            obstacle.transform.position = origin + seDir * 1.5f;
            obstacle.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.5f);

            // 玩家躲在障碍物正后方阴影内
            GameObject player = new GameObject("阴影中玩家", typeof(CircleCollider2D));
            player.transform.SetParent(root.transform, false);
            player.transform.position = origin + seDir * 2.4f;
            player.GetComponent<CircleCollider2D>().radius = 0.12f;
            Physics2D.SyncTransforms();

            vision.SetTarget(player.transform);
            vision.Rebuild();

            Assert.That(vision.CanSee(origin + seDir * 0.8f), Is.True, "障碍物前方应处于监控照射范围。");
            Assert.That(vision.CanSee(origin + seDir * 2.4f), Is.False, "障碍物背后阴影不应被监控看到。");
            Assert.That(vision.CanSeeTarget(player.transform), Is.False, "玩家躲在障碍物阴影下应视为未被发现。");

            // 验证中轴射线被障碍物截断，而边缘射线仍能到达最大射程，形成清晰阴影缺口
            float centerHitDistance = FindNearestSampleDistanceToDirection(vision, seDir);
            Assert.That(centerHitDistance, Is.LessThan(1.5f), "指向障碍物方向的视野网格应在障碍物前表面截断。");

            bool hasUnobstructedSideRay = false;
            foreach (VisionRaySample sample in vision.LastSamples)
            {
                if (!sample.Hit && sample.NormalizedRadius > 0.99f)
                {
                    hasUnobstructedSideRay = true;
                    break;
                }
            }
            Assert.That(hasUnobstructedSideRay, Is.True, "障碍物两侧未被挡住的光线应继续延伸至最大距离。");
        }

        [Test]
        public void Coverage_OuterWallClipsLightWithoutLeakingPastWall()
        {
            ProjectedVisionCone vision = CreateVision();
            Vector2 origin = vision.WorldOrigin;

            GameObject wall = new GameObject("外边界墙", typeof(BoxCollider2D));
            wall.transform.SetParent(root.transform, false);
            wall.transform.position = origin + new Vector2(1.4f, -0.7f);
            wall.GetComponent<BoxCollider2D>().size = new Vector2(0.2f, 10f);
            Physics2D.SyncTransforms();

            vision.Rebuild();

            foreach (VisionRaySample sample in vision.LastSamples)
                Assert.That(origin.x + sample.WorldOffset.x, Is.LessThanOrEqualTo(origin.x + 1.305f),
                    "外墙之后不应有任何监控显示范围越界。");
            Assert.That(vision.CanSee(origin + new Vector2(1.8f, -0.9f)), Is.False);
        }

        [Test]
        public void Coverage_PlayerCastsShadowWhileStillBeingDetected()
        {
            ProjectedVisionCone vision = CreateVision();
            Vector2 origin = vision.WorldOrigin;
            Vector2 seDir = VisionConeMath.ToWorldSpace(new Vector2(1f, -1f).normalized, settings.GroundScaleY).normalized;

            GameObject player = new GameObject("测试玩家", typeof(CircleCollider2D));
            player.transform.SetParent(root.transform, false);
            player.transform.position = origin + seDir * 1.4f;
            player.GetComponent<CircleCollider2D>().radius = 0.16f;
            Physics2D.SyncTransforms();

            vision.SetTarget(player.transform);
            vision.Rebuild();

            Assert.That(vision.CanSeeTarget(player.transform), Is.True, "玩家处于无遮挡光束中时必须正常被发现。");
            Assert.That(vision.CanSee(player.transform.position), Is.True, "玩家自身所在位置应判定可见。");
            Assert.That(vision.CanSee(origin + seDir * 2.2f), Is.False, "玩家身后区域应被玩家自身挡住形成阴影。");

            float centerRayDistance = FindNearestSampleDistanceToDirection(vision, seDir);
            Assert.That(centerRayDistance, Is.LessThan(1.35f), "指向玩家方向的视野网格应在玩家碰撞体前沿截断以投下阴影。");
        }

        [Test]
        public void Coverage_DynamicDoorOpeningAndClosingUpdatesShadowImmediately()
        {
            ProjectedVisionCone vision = CreateVision();
            Vector2 origin = vision.WorldOrigin;
            Vector2 seDir = VisionConeMath.ToWorldSpace(new Vector2(1f, -1f).normalized, settings.GroundScaleY).normalized;

            GameObject door = new GameObject("动态门禁", typeof(BoxCollider2D));
            door.transform.SetParent(root.transform, false);
            door.transform.position = origin + seDir * 1.2f;
            BoxCollider2D doorCollider = door.GetComponent<BoxCollider2D>();
            doorCollider.size = new Vector2(0.4f, 0.8f);
            Physics2D.SyncTransforms();

            Vector2 behindDoor = origin + seDir * 2.1f;
            vision.Rebuild();
            Assert.That(vision.CanSee(behindDoor), Is.False, "关门时门后应处于阴影中。");
            Assert.That(FindNearestSampleDistanceToDirection(vision, seDir), Is.LessThan(1.2f));

            // 模拟游玩中开门
            doorCollider.enabled = false;
            Physics2D.SyncTransforms();
            vision.Rebuild();
            Assert.That(vision.CanSee(behindDoor), Is.True, "开门后监控范围应立即穿透门洞照亮门后。");
            Assert.That(FindNearestSampleDistanceToDirection(vision, seDir), Is.GreaterThan(2.5f));
        }

        [Test]
        public void Coverage_DisablingAndEnablingReleasesAndRestoresMesh()
        {
            ProjectedVisionCone vision = CreateVision();
            Mesh previous = vision.GetComponent<MeshFilter>().sharedMesh;
            vision.enabled = false;
            Assert.That(previous == null, Is.True, "关闭组件时应释放临时网格。");
            Assert.That(vision.GetComponent<LineRenderer>().enabled, Is.False);

            vision.enabled = true;
            Assert.That(vision.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
            Assert.That(vision.GetComponent<MeshRenderer>().enabled, Is.True);
        }

        [Test]
        public void Coverage_UsesUpdatedSettingsAndReusesMesh()
        {
            ProjectedVisionCone vision = CreateVision();
            Mesh mesh = vision.GetComponent<MeshFilter>().sharedMesh;
            settings.ViewDistance = 4f;
            settings.ViewAngle = 90f;
            vision.Rebuild();

            Assert.That(vision.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            Vector3 firstPerimeter = mesh.vertices[1];
            Assert.That(VisionConeMath.ToGroundSpace(firstPerimeter, settings.GroundScaleY).magnitude,
                Is.EqualTo(4f).Within(0.002f));
        }

        [Test]
        public void SecurityCamera_UsesSharedOcclusionAndPlayerShadowRules()
        {
            root = new GameObject("测试通用摄像头");
            root.transform.position = new Vector3(120f, 120f, 0f);
            prototypeSettings = ScriptableObject.CreateInstance<PrototypeSettings>();
            prototypeSettings.ViewDistance = 5f;
            prototypeSettings.ViewAngle = 70f;

            GameObject fillGo = new GameObject("VisionFill", typeof(MeshFilter), typeof(MeshRenderer));
            fillGo.transform.SetParent(root.transform, false);
            GameObject outlineGo = new GameObject("VisionOutline", typeof(LineRenderer));
            outlineGo.transform.SetParent(root.transform, false);

            GameObject playerGo = new GameObject("Player", typeof(CircleCollider2D));
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.localPosition = new Vector3(2f, 0f, 0f);
            playerGo.GetComponent<CircleCollider2D>().radius = 0.2f;

            GameObject crateGo = new GameObject("Crate", typeof(BoxCollider2D));
            crateGo.transform.SetParent(root.transform, false);
            crateGo.transform.localPosition = new Vector3(1f, 0f, 0f);
            crateGo.GetComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.5f);

            SecurityCamera camera = root.AddComponent<SecurityCamera>();
            camera.Settings = prototypeSettings;
            camera.Player = playerGo.transform;
            camera.VisionFill = fillGo.GetComponent<MeshFilter>();
            camera.VisionOutline = outlineGo.GetComponent<LineRenderer>();
            camera.Facing = Vector2.right;
            camera.IsometricYScale = 1f;
            Physics2D.SyncTransforms();

            camera.UpdateVision();
            Assert.That(camera.CanSeePlayer(), Is.False, "玩家躲在障碍箱背后时 SecurityCamera 不应发现玩家。");

            crateGo.SetActive(false);
            Physics2D.SyncTransforms();
            camera.UpdateVision();
            Assert.That(camera.CanSeePlayer(), Is.True, "移除障碍物后 SecurityCamera 应立即发现玩家。");
            Assert.That(camera.CanSee((Vector2)root.transform.position + new Vector2(3.5f, 0f)), Is.False,
                "玩家身后仍应被玩家自身投下阴影遮挡。");
        }

        [Test]
        public void IsometricScene_CameraHasRealTimeOccludedVisionAndShadowBehindDataTerminal()
        {
            const string path = "Assets/IsometricPrototype/Scenes/Isometric25DPrototype.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            try
            {
                Transform camera = null;
                Tilemap groundMap = null;
                foreach (GameObject rootObj in scene.GetRootGameObjects())
                {
                    if (camera == null) camera = rootObj.transform.Find("Camera_C1_ReadOnly");
                    if (groundMap == null)
                    {
                        Transform gm = rootObj.transform.Find("GroundTilemap");
                        if (gm != null) groundMap = gm.GetComponent<Tilemap>();
                    }
                }

                Assert.That(camera, Is.Not.Null, "场景必须保留监控 C1。");
                Assert.That(groundMap, Is.Not.Null, "场景必须包含 GroundTilemap。");
                Transform coverage = camera.Find("VisionCone");
                Assert.That(coverage, Is.Not.Null, "监控缺少 VisionCone 子物体。");

                ProjectedVisionCone vision = coverage.GetComponent<ProjectedVisionCone>();
                Assert.That(vision, Is.Not.Null);
                Assert.That(vision.Target, Is.Not.Null, "监控应已绑定玩家目标以实现实时检测一致。");
                Assert.That(vision.Settings.EnableBeam, Is.True, "当前监控配置应单独启用镜头光束。");
                Assert.That(vision.BeamOrigin, Is.EqualTo(camera.Find("BeamOrigin")), "应绑定独立透镜锚点。");
                Assert.That(vision.BeamOrigin, Is.Not.Null);
                Assert.That(Vector2.Distance(vision.BeamOrigin.position, vision.WorldOrigin), Is.GreaterThan(0.1f),
                    "透镜锚点必须抬高，地面检测起点继续位于地面 pivot。");
                Assert.That(camera.GetComponentsInChildren<VisionBeamView>().Length, Is.EqualTo(1));

                Physics2D.SyncTransforms();
                vision.Rebuild();

                MeshRenderer fillRenderer = coverage.GetComponent<MeshRenderer>();
                VisionBeamView beamView = camera.GetComponentInChildren<VisionBeamView>(true);
                Assert.That(beamView, Is.Not.Null);
                MeshRenderer beamRenderer = beamView.GetComponent<MeshRenderer>();
                Mesh beamMesh = beamView.GetComponent<MeshFilter>().sharedMesh;
                LineRenderer outline = coverage.GetComponent<LineRenderer>();

                Assert.That(coverage.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
                Assert.That(fillRenderer.enabled, Is.False, "启用透镜光束时应隐藏脚底地面填充，由光束作为唯一填充主体。");
                Assert.That(beamRenderer.enabled, Is.True, "透镜光束应处于启用状态。");
                Assert.That(beamMesh, Is.Not.Null);
                Assert.That(Vector3.Distance(beamView.transform.TransformPoint(beamMesh.vertices[0]), vision.BeamOrigin.position),
                    Is.LessThan(0.0001f), "光束首顶点必须对齐蓝色透镜位置。");
                Assert.That(Vector3.Distance(vision.BeamOrigin.localPosition, CameraLensAnchorUtility.DefaultSoutheastLocalOffset),
                    Is.LessThan(0.001f), "原型东南向监控锚点应对齐实测蓝色透镜中心。");
                Assert.That(fillRenderer.sharedMaterial, Is.Not.Null);
                Assert.That(fillRenderer.sharedMaterial.shader.name, Is.EqualTo("AccessMaze/VisionCone"));
                Assert.That(outline.positionCount, Is.GreaterThan(10));
                Vector3 outlineStart = outline.useWorldSpace
                    ? outline.GetPosition(0)
                    : outline.transform.TransformPoint(outline.GetPosition(0));
                Vector3 outlineEnd = outline.useWorldSpace
                    ? outline.GetPosition(outline.positionCount - 1)
                    : outline.transform.TransformPoint(outline.GetPosition(outline.positionCount - 1));
                Assert.That(Vector2.Distance(outlineStart, vision.BeamOrigin.position), Is.LessThan(0.0001f),
                    "轮廓线起点必须位于蓝色透镜中心。");
                Assert.That(Vector2.Distance(outlineEnd, vision.BeamOrigin.position), Is.LessThan(0.0001f),
                    "轮廓线终点必须回到蓝色透镜中心。");
                Assert.That(fillRenderer.sortingOrder, Is.InRange(-6, -1));

                // 数据台在 (14, 8)，其正面黄色警戒交互区在 (13, 8) 应处于照射范围，背后 (14, 7) 应处于真实阴影盲区
                Vector2 interactionSpot = groundMap.GetCellCenterWorld(new Vector3Int(13, 8, 0));
                Vector2 behindTerminalShadow = groundMap.GetCellCenterWorld(new Vector3Int(14, 7, 0));
                Assert.That(vision.CanSee(interactionSpot), Is.True,
                    "数据台正面交互区 (13, 8) 必须位于监控照射范围内。");
                Assert.That(vision.CanSee(behindTerminalShadow), Is.False,
                    "数据台正后方 (14, 7) 必须位于数据台投下的真实阴影盲区内。");
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        [Test]
        public void IsometricBuilder_RepeatedAttachPreservesAdjustedLensAndGroundOrigin()
        {
            root = new GameObject("接入幂等性测试", typeof(SpriteRenderer));
            // 场景接入器位于默认编辑器程序集，通过反射跨越测试程序集边界。
            System.Type builder = System.Type.GetType("IsometricPrototype.Editor.IsometricCameraVisionBuilder, Assembly-CSharp-Editor");
            Assert.That(builder, Is.Not.Null);
            System.Reflection.MethodInfo attach = builder.GetMethod("Attach");
            var camera = root.GetComponent<SpriteRenderer>();
            var vision = (ProjectedVisionCone)attach.Invoke(null, new object[] { camera, null, null });
            Transform anchor = root.transform.Find("BeamOrigin");
            Assert.That(anchor, Is.Not.Null);
            Vector3 adjusted = new Vector3(0.15f, 0.38f, 0f);
            anchor.localPosition = adjusted;
            Vector2 groundOrigin = vision.WorldOrigin;
            attach.Invoke(null, new object[] { camera, null, null });
            Assert.That(root.GetComponentsInChildren<VisionBeamView>().Length, Is.EqualTo(1));
            Assert.That(root.GetComponentsInChildren<ProjectedVisionCone>().Length, Is.EqualTo(1));
            Assert.That(root.transform.Find("BeamOrigin"), Is.SameAs(anchor));
            Assert.That(anchor.localPosition, Is.EqualTo(adjusted));
            Assert.That(vision.WorldOrigin, Is.EqualTo(groundOrigin));
        }

        [Test]
        public void SecurityCamera_ProductionEntry_ProvidesDefaultBeamAndSharesOcclusionAcrossLifecycle()
        {
            root = new GameObject("通用监控默认光束测试根");
            root.transform.position = new Vector3(140f, 140f, 0f);
            prototypeSettings = ScriptableObject.CreateInstance<PrototypeSettings>();
            prototypeSettings.ViewDistance = 5f;
            prototypeSettings.ViewAngle = 70f;

            var playerGo = new GameObject("Player", typeof(CircleCollider2D));
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.localPosition = new Vector3(2.2f, 0f, 0f);
            playerGo.GetComponent<CircleCollider2D>().radius = 0.2f;

            var obstacleGo = new GameObject("Obstacle", typeof(BoxCollider2D));
            obstacleGo.transform.SetParent(root.transform, false);
            obstacleGo.transform.localPosition = new Vector3(1.2f, 0f, 0f);
            obstacleGo.GetComponent<BoxCollider2D>().size = new Vector2(0.45f, 0.45f);

            SecurityCamera camera = AccessMaze.Editor.SecurityCameraBuilder.Create(
                "Camera_Security_DefaultBeam",
                root.transform,
                prototypeSettings,
                playerGo.transform);
            camera.Facing = Vector2.right;
            camera.IsometricYScale = 1f;
            Physics2D.SyncTransforms();
            camera.UpdateVision();

            Assert.That(camera.EnableBeam, Is.True, "通过生产入口创建的 SecurityCamera 必须默认开启光束。");
            Assert.That(camera.BeamOrigin, Is.Not.Null, "必须自动创建并绑定独立透镜锚点 BeamOrigin。");
            Assert.That(camera.BeamView, Is.Not.Null, "必须自动创建并绑定 VisionBeamView。");
            Vector2 groundOrigin = camera.WorldOrigin;
            Assert.That(Vector2.Distance(camera.BeamOrigin.position, groundOrigin), Is.GreaterThan(0.1f),
                "透镜锚点必须独立于地面检测原点。");

            // 1. 正常状态：光束作为唯一填充主体，光束首顶点与轮廓线首尾均位于透镜，末端与地面遮挡采样完全一致。
            MeshRenderer fillRenderer = camera.VisionFill.GetComponent<MeshRenderer>();
            MeshRenderer beamRenderer = camera.BeamView.GetComponent<MeshRenderer>();
            MeshFilter beamFilter = camera.BeamView.GetComponent<MeshFilter>();
            Mesh beamMesh = beamFilter.sharedMesh;
            Assert.That(fillRenderer.enabled, Is.False, "启用光束时应隐藏脚底地面填充。");
            Assert.That(beamRenderer.enabled, Is.True, "正常监控状态应渲染透镜光束。");
            Assert.That(beamMesh, Is.Not.Null);
            Assert.That(Vector3.Distance(camera.BeamView.transform.TransformPoint(beamMesh.vertices[0]), camera.BeamOrigin.position),
                Is.LessThan(0.0001f), "光束首顶点世界坐标必须严格等于透镜位置。");
            Vector3 secOutlineStart = camera.VisionOutline.useWorldSpace
                ? camera.VisionOutline.GetPosition(0)
                : camera.VisionOutline.transform.TransformPoint(camera.VisionOutline.GetPosition(0));
            Vector3 secOutlineEnd = camera.VisionOutline.useWorldSpace
                ? camera.VisionOutline.GetPosition(camera.VisionOutline.positionCount - 1)
                : camera.VisionOutline.transform.TransformPoint(camera.VisionOutline.GetPosition(camera.VisionOutline.positionCount - 1));
            Assert.That(Vector2.Distance(secOutlineStart, camera.BeamOrigin.position), Is.LessThan(0.0001f),
                "SecurityCamera 轮廓线起点必须位于透镜位置。");
            Assert.That(Vector2.Distance(secOutlineEnd, camera.BeamOrigin.position), Is.LessThan(0.0001f),
                "SecurityCamera 轮廓线终点必须回到透镜位置。");
            Assert.That(camera.CanSeePlayer(), Is.False, "障碍物后的玩家应被遮挡。");

            bool hasOccludedSample = false;
            for (int i = 0; i < camera.LastSamples.Count; i++)
            {
                VisionRaySample sample = camera.LastSamples[i];
                Vector2 beamGroundPt = camera.BeamView.transform.TransformPoint(beamMesh.vertices[i + 1]);
                Assert.That(Vector2.Distance(beamGroundPt, groundOrigin + sample.WorldOffset), Is.LessThan(0.0001f),
                    "SecurityCamera 光束端点必须复用同一批地面遮挡采样。");
                hasOccludedSample |= sample.Hit;
            }
            Assert.That(hasOccludedSample, Is.True, "障碍物必须对 SecurityCamera 光束产生真实遮挡。");

            // 2. 幂等性：重复接入不产生重复节点，保留手工微调透镜锚点且地面原点不变。
            Vector3 tweakedLens = new Vector3(0.22f, 0.35f, 0f);
            camera.BeamOrigin.localPosition = tweakedLens;
            AccessMaze.Editor.SecurityCameraBuilder.AttachBeam(camera);
            Assert.That(camera.GetComponentsInChildren<VisionBeamView>(true).Length, Is.EqualTo(1));
            Assert.That(camera.BeamOrigin.localPosition, Is.EqualTo(tweakedLens));
            Assert.That(camera.WorldOrigin, Is.EqualTo(groundOrigin));

            // 3. 警戒颜色与 Mesh/材质复用：Detection 升至 1 时切换警戒红且不重建 Mesh 或材质。
            Material sharedMat = beamRenderer.sharedMaterial;
            typeof(SecurityCamera).GetProperty("Detection").SetValue(camera, 1f);
            camera.UpdateVision();
            Assert.That(beamFilter.sharedMesh, Is.SameAs(beamMesh), "更新光束应复用动态 Mesh。");
            Assert.That(beamRenderer.sharedMaterial, Is.SameAs(sharedMat), "更新光束应复用共享材质。");
            var alertProps = new MaterialPropertyBlock();
            beamRenderer.GetPropertyBlock(alertProps);
            Color alertColor = alertProps.GetColor("_Color");
            Assert.That(alertColor.r, Is.EqualTo(camera.AlertFillColor.r).Within(0.0001f));
            Assert.That(alertColor.g, Is.EqualTo(camera.AlertFillColor.g).Within(0.0001f));
            Assert.That(alertColor.a, Is.EqualTo(camera.BeamOpacity).Within(0.0001f));

            // 4. 授权暂停与释放恢复：暂停时地面与光束一起隐藏，释放后一起恢复。
            camera.GrantAuthorization();
            Assert.That(beamRenderer.enabled, Is.False, "监控授权暂停后透镜光束必须隐藏。");
            Assert.That(camera.VisionFill.gameObject.activeSelf, Is.False);
            camera.BeginRelease();
            Assert.That(beamRenderer.enabled, Is.True, "监控释放恢复本地监视后透镜光束必须恢复。");
            Assert.That(camera.VisionFill.gameObject.activeSelf, Is.True);

            // 5. 反复启停组件与整个对象：停用释放临时网格，重新启用后恢复渲染。
            for (int i = 0; i < 2; i++)
            {
                Mesh previousBeamMesh = beamFilter.sharedMesh;
                camera.enabled = false;
                Assert.That(previousBeamMesh == null, Is.True, "禁用 SecurityCamera 时应释放临时光束网格。");
                Assert.That(beamRenderer.enabled, Is.False);
                camera.enabled = true;
                Assert.That(beamFilter.sharedMesh, Is.Not.Null);
                Assert.That(beamRenderer.enabled, Is.True);
            }

            camera.gameObject.SetActive(false);
            Assert.That(beamRenderer.enabled, Is.False);
            camera.gameObject.SetActive(true);
            camera.UpdateVision();
            Assert.That(beamRenderer.enabled, Is.True);

            // 6. 显式关闭光束与缺失锚点：安全隐藏光束，同时保留地面遮挡检测。
            obstacleGo.SetActive(false);
            Physics2D.SyncTransforms();
            camera.EnableBeam = false;
            camera.UpdateVision();
            Assert.That(beamRenderer.enabled, Is.False, "显式关闭 EnableBeam 时应隐藏光束。");
            Assert.That(fillRenderer.enabled, Is.True, "显式关闭光束后应安全回退地面填充。");
            Assert.That(camera.CanSeePlayer(), Is.True, "关闭光束后 SecurityCamera 地面检测仍应有效。");

            camera.EnableBeam = true;
            Transform savedOrigin = camera.BeamOrigin;
            camera.ConfigureBeam(null, camera.BeamView);
            Assert.That(beamRenderer.enabled, Is.False, "缺失透镜锚点时应安全隐藏光束。");
            Assert.That(fillRenderer.enabled, Is.True, "缺失透镜锚点时应安全回退地面填充。");
            Assert.That(camera.CanSeePlayer(), Is.True);
            camera.ConfigureBeam(savedOrigin, camera.BeamView);
            Assert.That(beamRenderer.enabled, Is.True);
            Assert.That(fillRenderer.enabled, Is.False);
        }

        private ProjectedVisionCone CreateVision()
        {
            root = new GameObject("测试监控范围", typeof(ProjectedVisionCone));
            root.transform.position = new Vector3(100f, 100f, 0f);
            settings = ScriptableObject.CreateInstance<VisionConeSettings>();
            settings.ViewDistance = 3.5f;
            settings.ViewAngle = 70f;
            settings.GroundScaleY = 0.5f;
            settings.OcclusionMask = ~0;
            settings.BaseRayCount = 96;
            settings.EdgeResolveIterations = 6;
            Shader shader = Shader.Find("AccessMaze/VisionCone")
                ?? Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            material = new Material(shader);
            ProjectedVisionCone vision = root.GetComponent<ProjectedVisionCone>();
            vision.Configure(settings, material, null, null);
            return vision;
        }

        private static float FindNearestSampleDistanceToDirection(ProjectedVisionCone vision, Vector2 worldDir)
        {
            float bestDot = -2f;
            float bestDistance = float.MaxValue;
            foreach (VisionRaySample sample in vision.LastSamples)
            {
                if (sample.WorldOffset.sqrMagnitude <= 1e-8f) continue;
                float dot = Vector2.Dot(sample.WorldOffset.normalized, worldDir.normalized);
                if (dot > bestDot)
                {
                    bestDot = dot;
                    bestDistance = sample.WorldDistance;
                }
            }
            return bestDistance;
        }
    }
}
