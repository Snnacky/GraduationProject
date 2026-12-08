using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class SecurityGuardBuilder
    {
        [MenuItem("权限迷城/接入安保机器人")]
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("请先退出运行模式。");
            var scene = EditorSceneManager.GetActiveScene();
            PrototypeSession session = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<PrototypeSession>(true)).FirstOrDefault();
            if (session == null) throw new InvalidOperationException("当前场景没有关卡会话。");
            if (!Apply(session)) return;
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        public static bool Apply(PrototypeSession session)
        {
            // 已接入时保留巡逻路线、外观、参数和已有场景编辑结果。
            foreach (GameObject root in session.gameObject.scene.GetRootGameObjects())
            {
                SecurityGuard existing = root.GetComponentInChildren<SecurityGuard>(true);
                if (existing != null) return EnsureOccupant(existing);
            }
            string folder = session.Network == null ? "Assets/AccessMaze/Generated" : "Assets/AccessMaze/Generated/Isolation";
            string path = folder + "/GuardSettings.asset";
            GuardSettings settings = AssetDatabase.LoadAssetAtPath<GuardSettings>(path);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<GuardSettings>();
                AssetDatabase.CreateAsset(settings, path);
            }
            Vector2 home = session.Network == null ? new Vector2(2f, -5.8f) : new Vector2(8.8f, 5.7f);
            var go = new GameObject("安保机器人 S1");
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, session.gameObject.scene);
            go.transform.position = home;
            go.layer = 2;
            var navigator = go.AddComponent<GuardNavigator>();
            navigator.Settings = settings;
            navigator.Door = session.Door;
            var guard = go.AddComponent<SecurityGuard>();
            guard.Settings = settings;
            guard.Session = session;
            guard.PatrolPoints = new[] { home + Vector2.right * (session.Network == null ? 1.6f : 2f), home };
            EnsureOccupant(guard);
            var bodyObject = new GameObject("机器人外观", typeof(SpriteRenderer));
            bodyObject.transform.SetParent(go.transform, false);
            var body = bodyObject.GetComponent<SpriteRenderer>();
            body.sprite = AssetDatabase.LoadAllAssetsAtPath("Assets/AccessMaze/Art/Isolation/05_ui/device_icons_v2.png")
                .OfType<Sprite>().FirstOrDefault(sprite => sprite.name == "DeviceIcons_08");
            if (body.sprite == null) body.sprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/AccessMaze/Generated/White.png");
            body.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/AccessMaze/Generated/PrototypeSprite.mat");
            body.sortingOrder = 11;
            Vector2 size = body.sprite.bounds.size;
            bodyObject.transform.localScale = Vector3.one * Mathf.Min(0.75f / size.x, 0.8f / size.y);
            var labelObject = new GameObject("安保状态", typeof(TextMesh));
            labelObject.transform.SetParent(go.transform, false);
            labelObject.transform.localPosition = new Vector3(0f, 0.7f, -0.2f);
            labelObject.transform.localScale = Vector3.one * 0.035f;
            var label = labelObject.GetComponent<TextMesh>();
            label.text = "安保 S1 · 巡逻";
            label.anchor = TextAnchor.MiddleCenter;
            label.fontSize = 36;
            label.font = ProjectTypography.LoadPrimaryFont();
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.GetComponent<MeshRenderer>().sortingOrder = 13;
            var visionObject = new GameObject("安保视野轮廓", typeof(LineRenderer));
            visionObject.transform.SetParent(go.transform, false);
            var vision = visionObject.GetComponent<LineRenderer>();
            vision.sharedMaterial = body.sharedMaterial;
            vision.startWidth = vision.endWidth = 0.018f;
            vision.sortingOrder = -5;
            var presenter = go.AddComponent<GuardVisualPresenter>();
            presenter.Guard = guard;
            presenter.Body = body;
            presenter.Label = label;
            presenter.Vision = vision;
            return true;
        }

        private static bool EnsureOccupant(SecurityGuard guard)
        {
            var navigator = guard.GetComponent<GuardNavigator>();
            if (navigator.Occupant != null) return false;
            CircleCollider2D occupant = guard.GetComponent<CircleCollider2D>();
            if (occupant == null)
            {
                occupant = guard.gameObject.AddComponent<CircleCollider2D>();
                occupant.radius = guard.Settings.Radius;
                occupant.isTrigger = true;
            }
            navigator.Occupant = occupant;
            EditorUtility.SetDirty(navigator);
            return true;
        }
    }
}
