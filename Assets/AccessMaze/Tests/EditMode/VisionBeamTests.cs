using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace AccessMaze.Tests
{
    public sealed class VisionBeamTests
    {
        private GameObject root;
        private VisionConeSettings settings;
        private Material material;

        [TearDown]
        public void TearDown()
        {
            if (root != null) Object.DestroyImmediate(root);
            if (settings != null) Object.DestroyImmediate(settings);
            if (material != null) Object.DestroyImmediate(material);
        }

        [Test]
        public void Beam_UsesLensAnchorAndExistingOcclusionSamplesWithoutMovingGroundOrigin()
        {
            ProjectedVisionCone vision = CreateVision(out VisionBeamView beam, out Transform anchor);
            Vector2 groundOrigin = vision.WorldOrigin;
            var obstacle = new GameObject("光束遮挡物", typeof(BoxCollider2D));
            obstacle.transform.SetParent(root.transform, false);
            obstacle.transform.localPosition = new Vector3(1.4f, -0.7f, 0f);
            Physics2D.SyncTransforms();
            vision.Rebuild();

            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Assert.That(Vector3.Distance(beam.transform.TransformPoint(vertices[0]), anchor.position), Is.LessThan(0.0001f));
            Assert.That(vertices.Length, Is.GreaterThanOrEqualTo(vision.LastSamples.Count + 1));
            bool hit = false;
            for (int i = 0; i < vision.LastSamples.Count; i++)
            {
                VisionRaySample sample = vision.LastSamples[i];
                Vector2 actual = beam.transform.TransformPoint(vertices[i + 1]);
                Assert.That(Vector2.Distance(actual, groundOrigin + sample.WorldOffset), Is.LessThan(0.0001f));
                hit |= sample.Hit;
            }
            Assert.That(hit, Is.True, "必须验证真实遮挡采样的端点。");
            Assert.That(vision.WorldOrigin, Is.EqualTo(groundOrigin));
            Assert.That(vision.GetComponent<MeshFilter>().sharedMesh.vertices[0].magnitude, Is.LessThan(0.0001f));
        }

        [Test]
        public void Beam_DepthDiscontinuityDoesNotConnectAcrossShadowAndTopologyRefreshesAtSameCount()
        {
            CreateVision(out VisionBeamView beam, out Transform anchor);
            var samples = new List<VisionRaySample>
            {
                new VisionRaySample { WorldOffset = new Vector2(1f, 0f), WorldDistance = 1f, NormalizedRadius = 0.25f, Hit = true },
                new VisionRaySample { WorldOffset = new Vector2(1f, 0.1f), WorldDistance = 1.005f, NormalizedRadius = 0.251f, Hit = true },
                new VisionRaySample { WorldOffset = new Vector2(4f, 0.5f), WorldDistance = 4.03f, NormalizedRadius = 1f },
                new VisionRaySample { WorldOffset = new Vector2(4f, 0.6f), WorldDistance = 4.045f, NormalizedRadius = 1f }
            };
            ApplySamples(beam, samples, anchor.position);
            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(ConnectsEndpoints(mesh, 2, 3), Is.False,
                "近端遮挡与远端自由采样之间不能直接跨接阴影缺口。");
            Assert.That(mesh.triangles.Length, Is.EqualTo(9), "应保留遮挡前的光束面片。");

            VisionRaySample moved = samples[1];
            moved.WorldDistance = 3f;
            moved.NormalizedRadius = 0.75f;
            samples[1] = moved;
            ApplySamples(beam, samples, anchor.position);
            Assert.That(ConnectsEndpoints(mesh, 1, 2), Is.False);
            Assert.That(ConnectsEndpoints(mesh, 2, 3), Is.False,
                "采样数量不变时也必须更新跳变处的拓扑。");
            Assert.That(mesh.vertexCount, Is.EqualTo(7), "两个深度跳变应各自产生近端裁剪顶点。");
        }

        [Test]
        public void Beam_ContinuousSurfaceWithChangingDepthHasNoRadialCrack()
        {
            CreateVision(out VisionBeamView beam, out Transform anchor);
            var surface = new GameObject("连续机柜表面", typeof(BoxCollider2D));
            surface.transform.SetParent(root.transform, false);
            var collider = surface.GetComponent<BoxCollider2D>();
            var samples = new[] { Sample(0f, 3f, collider), Sample(0.7f, 2.8f, collider) };
            Assert.That(Mathf.Abs(samples[0].WorldDistance - samples[1].WorldDistance),
                Is.GreaterThan(settings.EdgeDistanceThreshold));

            ApplySamples(beam, samples, anchor.position);

            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            Assert.That(ConnectsEndpoints(mesh, 1, 2), Is.True,
                "同一连续表面的正常深度变化不能被误当作阴影断层。");
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void Beam_RealDepthJumpKeepsNearLensLitAndFarShadowEmpty(bool sameCollider, bool reverse)
        {
            CreateVision(out VisionBeamView beam, out Transform anchor);
            var surface = new GameObject("真实遮挡边缘", typeof(BoxCollider2D));
            surface.transform.SetParent(root.transform, false);
            var collider = surface.GetComponent<BoxCollider2D>();
            var samples = new[] { Sample(0f, 1f, collider), Sample(0.01f, 4f, sameCollider ? collider : null) };
            if (reverse) System.Array.Reverse(samples);
            ApplySamples(beam, samples, anchor.position);

            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            Vector3[] vertices = mesh.vertices;
            Vector3 nearLens = vertices[0] * 0.9f + vertices[1] * 0.05f + vertices[2] * 0.05f;
            Vector3 behindOccluder = (vertices[1] + vertices[2]) * 0.5f;
            Assert.That(IsCovered(mesh, nearLens), Is.True,
                "真实深度跳变只能裁掉遮挡后的光束，不能将近镜头部分一起挖空。");
            Assert.That(IsCovered(mesh, behindOccluder), Is.False, "远端阴影区域仍必须保持断开。");
            Assert.That(ConnectsEndpoints(mesh, 1, 2), Is.False);
        }

        [Test]
        public void Beam_RepeatedRefreshReusesMeshAndSharedMaterialWithIndependentAppearance()
        {
            ProjectedVisionCone vision = CreateVision(out VisionBeamView beam, out _);
            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            for (int i = 0; i < 20; i++) vision.Rebuild();
            Assert.That(beam.GetComponent<MeshFilter>().sharedMesh, Is.SameAs(mesh));
            MeshRenderer renderer = beam.GetComponent<MeshRenderer>();
            Assert.That(renderer.sharedMaterial, Is.SameAs(material));
            Assert.That(renderer.sortingOrder, Is.EqualTo(-6));
            var beamProperties = new MaterialPropertyBlock();
            var groundProperties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(beamProperties);
            vision.GetComponent<MeshRenderer>().GetPropertyBlock(groundProperties);
            Assert.That(beamProperties.GetColor("_Color").a, Is.EqualTo(0.08f).Within(0.0001f));
            Assert.That(groundProperties.GetColor("_Color").a, Is.EqualTo(settings.FillColor.a).Within(0.0001f));
        }

        [Test]
        public void Beam_AlertColorUsesDetectionWithoutMutatingMaterial()
        {
            CreateVision(out VisionBeamView beam, out Transform anchor);
            var samples = new[] { new VisionRaySample { WorldOffset = Vector2.right }, new VisionRaySample { WorldOffset = Vector2.up } };
            ApplySamples(beam, samples, anchor.position, 1f);
            var properties = new MaterialPropertyBlock();
            beam.GetComponent<MeshRenderer>().GetPropertyBlock(properties);
            Color color = properties.GetColor("_Color");
            Assert.That(color.r, Is.EqualTo(settings.AlertFillColor.r).Within(0.0001f));
            Assert.That(color.g, Is.EqualTo(settings.AlertFillColor.g).Within(0.0001f));
            Assert.That(color.a, Is.EqualTo(0.08f).Within(0.0001f));
        }

        [Test]
        public void Beam_MissingAnchorOrDisabledSettingHidesBeamAndPreservesDetection()
        {
            ProjectedVisionCone vision = CreateVision(out VisionBeamView beam, out Transform anchor);
            Vector2 point = vision.WorldOrigin + new Vector2(1f, -0.5f);
            Assert.That(vision.CanSee(point), Is.True);
            vision.ConfigureBeam(null, beam);
            vision.Rebuild();
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(vision.CanSee(point), Is.True);
            Assert.That(vision.GetComponent<MeshRenderer>().enabled, Is.True);

            vision.ConfigureBeam(anchor, beam);
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.True);
            settings.EnableBeam = false;
            vision.Rebuild();
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.False);
            Assert.That(vision.CanSee(point), Is.True);
            settings.EnableBeam = true;
            vision.Rebuild();
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.True);
        }

        [Test]
        public void Beam_RepeatedDisableEnableReleasesAndRestoresResources()
        {
            ProjectedVisionCone vision = CreateVision(out VisionBeamView beam, out _);
            for (int i = 0; i < 3; i++)
            {
                Mesh previous = beam.GetComponent<MeshFilter>().sharedMesh;
                vision.enabled = false;
                Assert.That(previous == null, Is.True, "关闭监控必须释放临时光束网格。");
                Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.False);
                vision.enabled = true;
                Assert.That(beam.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);
                Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.True);
            }
        }

        [Test]
        public void Beam_ViewDisableAndWholeObjectReactivationRestoreRendering()
        {
            ProjectedVisionCone vision = CreateVision(out VisionBeamView beam, out _);
            Mesh previous = beam.GetComponent<MeshFilter>().sharedMesh;
            beam.enabled = false;
            vision.Rebuild();
            Assert.That(previous == null, Is.True);
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.False);
            beam.enabled = true;
            vision.Rebuild();
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.True);
            root.SetActive(false);
            root.SetActive(true);
            vision.Rebuild();
            Assert.That(beam.GetComponent<MeshRenderer>().enabled, Is.True);
        }

        [Test]
        public void Beam_DefaultConfigurationKeepsExistingCamerasOptedOut()
        {
            settings = ScriptableObject.CreateInstance<VisionConeSettings>();
            Assert.That(settings.EnableBeam, Is.False);
            Assert.That(settings.BeamOpacity, Is.EqualTo(0.08f));
        }

        private ProjectedVisionCone CreateVision(out VisionBeamView beam, out Transform anchor)
        {
            root = new GameObject("光束测试监控", typeof(ProjectedVisionCone));
            root.transform.position = new Vector3(100f, 100f, 0f);
            root.transform.localScale = new Vector3(1.2f, 0.9f, 1f);
            settings = ScriptableObject.CreateInstance<VisionConeSettings>();
            settings.EnableBeam = true;
            material = new Material(Shader.Find("AccessMaze/VisionCone"));
            anchor = new GameObject("BeamOrigin").transform;
            anchor.SetParent(root.transform, false);
            anchor.localPosition = new Vector3(0.1f, 0.65f, 0f);
            var beamObject = new GameObject("VisionBeam", typeof(VisionBeamView));
            beamObject.transform.SetParent(root.transform, false);
            beam = beamObject.GetComponent<VisionBeamView>();
            ProjectedVisionCone vision = root.GetComponent<ProjectedVisionCone>();
            vision.ConfigureBeam(anchor, beam);
            vision.Configure(settings, material, null, null);
            return vision;
        }

        private void ApplySamples(VisionBeamView beam, IReadOnlyList<VisionRaySample> samples, Vector3 anchor, float detection = 0f)
        {
            beam.ApplySamples(samples, root.transform.position, anchor, settings, material, detection);
        }

        private VisionRaySample Sample(float angleDegrees, float groundDistance, Collider2D collider)
        {
            float angle = angleDegrees * Mathf.Deg2Rad;
            Vector2 offset = VisionConeMath.ToWorldSpace(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * groundDistance,
                settings.GroundScaleY);
            return new VisionRaySample
            {
                GroundAngle = angle,
                WorldOffset = offset,
                WorldDistance = offset.magnitude,
                NormalizedRadius = groundDistance / settings.ViewDistance,
                Hit = collider != null,
                Collider = collider
            };
        }

        private static bool ConnectsEndpoints(Mesh mesh, int a, int b)
        {
            int[] indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                bool hasA = indices[i] == a || indices[i + 1] == a || indices[i + 2] == a;
                bool hasB = indices[i] == b || indices[i + 1] == b || indices[i + 2] == b;
                if (hasA && hasB) return true;
            }
            return false;
        }

        private static bool IsCovered(Mesh mesh, Vector2 point)
        {
            Vector3[] vertices = mesh.vertices;
            int[] indices = mesh.triangles;
            for (int i = 0; i < indices.Length; i += 3)
            {
                Vector2 a = vertices[indices[i]];
                Vector2 b = vertices[indices[i + 1]];
                Vector2 c = vertices[indices[i + 2]];
                float x = Cross(b - a, point - a);
                float y = Cross(c - b, point - b);
                float z = Cross(a - c, point - c);
                if ((x >= -1e-6f && y >= -1e-6f && z >= -1e-6f)
                    || (x <= 1e-6f && y <= 1e-6f && z <= 1e-6f)) return true;
            }
            return false;
        }

        private static float Cross(Vector2 a, Vector2 b) => a.x * b.y - a.y * b.x;
    }
}
