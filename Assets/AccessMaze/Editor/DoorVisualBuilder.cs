using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.U2D.Sprites;
using UnityEngine;

namespace AccessMaze.Editor
{
    public static class DoorVisualBuilder
    {
        private static readonly string[] States = { "Closed", "HalfOpen", "Open", "Locked" };

        [MenuItem("权限迷城/校准隔离关门框与遮挡")]
        public static void ApplyToOpenScene()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("请先退出运行模式，再校准门框。");
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != IsolationSceneBuilder.ScenePath)
                throw new InvalidOperationException("请先打开隔离作业场景。");
            foreach (var root in scene.GetRootGameObjects())
            {
                var session = root.GetComponentInChildren<PrototypeSession>();
                if (session == null) continue;
                Apply(session);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                return;
            }
            throw new InvalidOperationException("场景缺少关卡系统。");
        }

        public static void Apply(PrototypeSession session)
        {
            if (session == null || session.Door == null || session.Hud == null || session.Hud.Art == null)
                throw new InvalidOperationException("门框校准缺少门禁或素材配置。");
            var presentation = session.Door.GetComponent<IsolationDevicePresenter>();
            if (presentation == null) throw new InvalidOperationException("门禁缺少外观组件。");
            IsolationArtSet art = session.Hud.Art;
            EnsureParts(art);
            var view = session.Door.GetComponent<DoorVisualPresenter>();
            bool created = view == null;
            if (created) view = Undo.AddComponent<DoorVisualPresenter>(session.Door.gameObject);
            Undo.RecordObject(presentation, "校准门洞尺寸");
            if (created && (presentation.DisplaySize - new Vector2(1.5f, 2.5f)).sqrMagnitude < 0.0001f)
                presentation.DisplaySize = new Vector2(0.8f, 2.6f);
            Undo.RecordObject(view, "接入门框遮挡");
            view.Door = session.Door;
            view.Art = art;
            view.Panel = presentation.Visual;
            view.Panel.name = "门板外观";
            BoxCollider2D northBarrier = EnsureFrame(session.Door.transform, "北侧门框", out var north);
            BoxCollider2D southBarrier = EnsureFrame(session.Door.transform, "南侧门框", out var south);
            view.NorthFrame = north;
            view.SouthFrame = south;
            view.NorthFrame.sharedMaterial = view.SouthFrame.sharedMaterial = view.Panel.sharedMaterial;
            view.PlayerFeet = session.Player.Find("PlayerVisual");
            if (view.PlayerFeet == null) throw new InvalidOperationException("玩家缺少脚底对齐的外观节点。");
            view.PlayerVisual = view.PlayerFeet.GetComponent<SpriteRenderer>();
            presentation.DoorView = view;
            view.Refresh();
            ApplyGeometry(view, northBarrier, southBarrier, presentation.DisplaySize);
            view.RefreshDepth();
            EditorUtility.SetDirty(view);
            EditorUtility.SetDirty(presentation);
            EditorUtility.SetDirty(view.Panel);
            EditorUtility.SetDirty(view.Panel.transform);
            EditorUtility.SetDirty(northBarrier);
            EditorUtility.SetDirty(southBarrier);
            EditorUtility.SetDirty(session.Door.Barrier);
        }

        private static void ApplyGeometry(DoorVisualPresenter view, BoxCollider2D north, BoxCollider2D south, Vector2 size)
        {
            float width = Mathf.Max(view.Door.Barrier.size.x, size.x);
            float height = Mathf.Max(1f, size.y);
            float northScale = width / view.NorthFrame.sprite.bounds.size.x;
            float southScale = width / view.SouthFrame.sprite.bounds.size.x;
            float northHeight = view.NorthFrame.sprite.bounds.size.y * northScale;
            float southHeight = view.SouthFrame.sprite.bounds.size.y * southScale;
            // 在编辑阶段固定物理门洞，运行时切换贴图不会改变碰撞范围。
            north.transform.localPosition = new Vector3(0, height * 0.5f - northHeight * 0.5f, 0);
            south.transform.localPosition = new Vector3(0, -height * 0.5f + southHeight * 0.5f, 0);
            view.NorthFrame.transform.localScale = Vector3.one * northScale;
            view.SouthFrame.transform.localScale = Vector3.one * southScale;
            north.size = new Vector2(view.Door.Barrier.size.x, northHeight);
            south.size = new Vector2(view.Door.Barrier.size.x, southHeight);
            float openingHeight = Mathf.Max(0.5f, height - northHeight - southHeight);
            view.Panel.transform.localPosition = new Vector3(0, (southHeight - northHeight) * 0.5f, 0);
            view.Panel.transform.localScale = new Vector3(view.Door.Barrier.size.x / view.Panel.sprite.bounds.size.x,
                openingHeight / view.Panel.sprite.bounds.size.y, 1);
            view.Door.Barrier.size = new Vector2(view.Door.Barrier.size.x, openingHeight + 0.01f);
        }

        private static BoxCollider2D EnsureFrame(Transform parent, string name, out SpriteRenderer visual)
        {
            Transform child = parent.Find(name);
            if (child == null)
            {
                var created = new GameObject(name);
                Undo.RegisterCreatedObjectUndo(created, "创建实体门框");
                created.transform.SetParent(parent, false);
                child = created.transform;
            }
            child.gameObject.layer = 9;
            var collider = child.GetComponent<BoxCollider2D>();
            if (collider == null) collider = Undo.AddComponent<BoxCollider2D>(child.gameObject);
            collider.enabled = true;
            collider.isTrigger = false;
            Transform display = child.Find("门框外观");
            if (display == null)
            {
                var created = new GameObject("门框外观");
                Undo.RegisterCreatedObjectUndo(created, "创建门框外观");
                created.transform.SetParent(child, false);
                display = created.transform;
            }
            visual = display.GetComponent<SpriteRenderer>();
            if (visual == null) visual = Undo.AddComponent<SpriteRenderer>(display.gameObject);
            return collider;
        }

        private static void EnsureParts(IsolationArtSet art)
        {
            if (art.Door == null || art.Door.Length != 4)
                throw new InvalidOperationException("缺少四种门禁状态。");
            string path = AssetDatabase.GetAssetPath(art.Door[0]);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            var factories = new SpriteDataProviderFactories();
            factories.Init();
            var provider = factories.GetSpriteEditorDataProviderFromObject(importer);
            provider.InitSpriteEditorDataProvider();
            var rectangles = new List<SpriteRect>(provider.GetSpriteRects());
            bool changed = false;
            for (int i = 0; i < States.Length; i++)
            {
                Rect frame = art.Door[i].rect;
                changed |= AddPart(rectangles, "DoorNorth_" + States[i], frame, new Rect(0, 0.8f, 1, 0.2f));
                changed |= AddPart(rectangles, "DoorSouth_" + States[i], frame, new Rect(0, 0, 1, 0.2f));
                changed |= AddPart(rectangles, "DoorPanel_" + States[i], frame, new Rect(0.14f, 0.22f, 0.16f, 0.48f));
            }
            if (changed)
            {
                provider.SetSpriteRects(rectangles.ToArray());
                provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(
                    rectangles.Select(rect => new SpriteNameFileIdPair(rect.name, rect.spriteID)));
                provider.Apply();
                importer.SaveAndReimport();
            }
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToArray();
            Sprite[] north = States.Select(state => sprites.Single(sprite => sprite.name == "DoorNorth_" + state)).ToArray();
            Sprite[] south = States.Select(state => sprites.Single(sprite => sprite.name == "DoorSouth_" + state)).ToArray();
            Sprite[] panel = States.Select(state => sprites.Single(sprite => sprite.name == "DoorPanel_" + state)).ToArray();
            bool bindingsChanged = !art.DoorNorthFrames.SequenceEqual(north) || !art.DoorSouthFrames.SequenceEqual(south)
                || !art.DoorPanelFrames.SequenceEqual(panel);
            if (!bindingsChanged) return;
            art.DoorNorthFrames = north;
            art.DoorSouthFrames = south;
            art.DoorPanelFrames = panel;
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssetIfDirty(art);
        }

        private static bool AddPart(List<SpriteRect> rectangles, string name, Rect frame, Rect normalized)
        {
            if (rectangles.Any(rectangle => rectangle.name == name)) return false;
            int left = Mathf.RoundToInt(frame.x + frame.width * normalized.xMin);
            int bottom = Mathf.RoundToInt(frame.y + frame.height * normalized.yMin);
            int right = Mathf.RoundToInt(frame.x + frame.width * normalized.xMax);
            int top = Mathf.RoundToInt(frame.y + frame.height * normalized.yMax);
            rectangles.Add(new SpriteRect { name = name, spriteID = GUID.Generate(),
                rect = new Rect(left, bottom, right - left, top - bottom), alignment = SpriteAlignment.Center,
                pivot = new Vector2(0.5f, 0.5f), border = Vector4.zero });
            return true;
        }
    }
}
