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
            Assert.That(vertices.Length, Is.EqualTo(vision.LastSamples.Count + 1));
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
                new VisionRaySample { WorldOffset = new Vector2(1f, 0f), WorldDistance = 1f, Hit = true },
                new VisionRaySample { WorldOffset = new Vector2(1f, 0.1f), WorldDistance = 1.005f, Hit = true },
                new VisionRaySample { WorldOffset = new Vector2(4f, 0.5f), WorldDistance = 4.03f },
                new VisionRaySample { WorldOffset = new Vector2(4f, 0.6f), WorldDistance = 4.045f }
            };
            ApplySamples(beam, samples, anchor.position);
            Mesh mesh = beam.GetComponent<MeshFilter>().sharedMesh;
            CollectionAssert.AreEqual(new[] { 0, 2, 1, 0, 4, 3 }, mesh.triangles,
                "近端遮挡与远端自由采样之间必须断面，不能跨接阴影缺口。");

            VisionRaySample moved = samples[1];
            moved.WorldDistance = 3f;
            samples[1] = moved;
            ApplySamples(beam, samples, anchor.position);
            CollectionAssert.AreEqual(new[] { 0, 4, 3 }, mesh.triangles,
                "采样数量不变时也必须更新跳变处的拓扑。");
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
    }
}
