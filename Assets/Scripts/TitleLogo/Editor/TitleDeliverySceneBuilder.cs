using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace UISample.TitleLogo.Editor
{
    /// <summary>
    /// Builds TitleDeliveryScene + TitleDeliveryLogo prefab from the layered "택배왔송" PNGs.
    /// Every layer PNG shares the same canvas (1082x1072), so each sprite's rect inside its texture is
    /// exactly where it sits in the composed logo.
    /// </summary>
    public static class TitleDeliverySceneBuilder
    {
        private const string ArtRoot = "Assets/UI샘플/TitleLogo";
        private const string BoxPath = ArtRoot + "/TItleBox.png";
        private const string TruckPath = ArtRoot + "/TitleTruck.png";
        private const string ScannerPath = ArtRoot + "/TitleBarcord.png";
        private const string TextPath = ArtRoot + "/TitleText.png";

        private const string FxFolder = "Assets/Generated/TitleDelivery";
        private const string DustTexPath = FxFolder + "/DustPuff.png";
        private const string RingTexPath = FxFolder + "/Ring.png";
        private const string ScanLineTexPath = FxFolder + "/ScanLine.png";

        private const string PrefabFolder = "Assets/Prefabs/TitleLogo";
        private const string PrefabPath = PrefabFolder + "/TitleDeliveryLogo.prefab";
        private const string ScenePath = "Assets/Scenes/TitleDeliveryScene.unity";
        private const string FontPath = "Assets/Fonts/MALGUN SDF.asset";

        // Letter split points of TitleText.png in texture px (x from the left edge): 택 | 배 | 왔 | 송
        private static readonly float[] LetterCutsPx = { 297f, 543f, 783f };
        private const float LetterOverlapPx = 2f;
        private const int DustPoolSize = 10;
        private const int RingCount = 3;

        private static readonly Color BgColor = Hex("#EAF2FC");
        private static readonly Color DustColor = Hex("#F0D6C3");
        private static readonly Color RingColor = Hex("#F5B24A");

        [MenuItem("Tools/TitleLogo/Build Delivery Title Scene (택배왔송)")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            Sprite box = LoadSprite(BoxPath);
            Sprite truck = LoadSprite(TruckPath);
            Sprite scanner = LoadSprite(ScannerPath);
            Sprite text = LoadSprite(TextPath);
            if (box == null || truck == null || scanner == null || text == null)
            {
                Debug.LogError("[TitleDelivery] Layer sprites not found under " + ArtRoot);
                return;
            }

            EnsureFxTextures(out Sprite dust, out Sprite ring, out Sprite scanLine);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
            camGo.tag = "MainCamera";
            var cam = camGo.GetComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = BgColor;
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var canvasGo = new GameObject("TitleDeliveryCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand; // logo always fits, portrait or landscape
            scaler.referenceResolution = new Vector2(1400f, 1400f);

            var bg = CreateUI("BG", canvasGo.transform);
            StretchFull(bg);
            var bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = BgColor;
            bgImg.raycastTarget = false;

            // ---------------------------------------------------------------- logo root
            Vector2 canvasSize = new Vector2(box.texture.width, box.texture.height);
            var root = CreateUI("TitleDeliveryLogo", canvasGo.transform);
            root.sizeDelta = canvasSize;
            root.anchoredPosition = new Vector2(0f, 40f);

            // Draw order (back → front): dust, box, scan line, text, rings, scanner, truck.
            var dustLayer = CreateUI("FX_Dust", root);
            dustLayer.sizeDelta = canvasSize;
            var dustPool = new CanvasGroup[DustPoolSize];
            for (int i = 0; i < DustPoolSize; i++)
            {
                var d = CreateUI("Dust_" + i, dustLayer);
                d.sizeDelta = new Vector2(110f, 110f);
                AddImage(d, dust, DustColor);
                dustPool[i] = d.gameObject.AddComponent<CanvasGroup>();
                dustPool[i].alpha = 0f;
            }

            var boxRt = PlaceLayer("Box", root, box, canvasSize, new Vector2(0.5f, 0f));

            var scanRt = CreateUI("FX_ScanLine", root);
            scanRt.sizeDelta = new Vector2(980f, 56f);
            scanRt.anchoredPosition = new Vector2(boxRt.anchoredPosition.x, 0f);
            AddImage(scanRt, scanLine, Color.white);
            var scanGroup = scanRt.gameObject.AddComponent<CanvasGroup>();
            scanGroup.alpha = 0f;

            CanvasGroup[] letters;
            var textRoot = BuildText(root, text, canvasSize, out letters, out GameObject textFull);

            var scannerRt = PlaceLayer("Scanner", root, scanner, canvasSize, new Vector2(0.5f, 0.5f));

            var ringLayer = CreateUI("FX_Rings", root);
            ringLayer.sizeDelta = canvasSize;
            ringLayer.SetSiblingIndex(scannerRt.GetSiblingIndex()); // behind the scanner
            var rings = new CanvasGroup[RingCount];
            for (int i = 0; i < RingCount; i++)
            {
                var r = CreateUI("Ring_" + i, ringLayer);
                r.sizeDelta = new Vector2(340f, 340f);
                r.anchoredPosition = scannerRt.anchoredPosition;
                AddImage(r, ring, RingColor);
                rings[i] = r.gameObject.AddComponent<CanvasGroup>();
                rings[i].alpha = 0f;
            }

            var truckRt = PlaceLayer("Truck", root, truck, canvasSize, new Vector2(0.5f, 0.5f));
            var truckGroup = truckRt.gameObject.AddComponent<CanvasGroup>();

            // ---------------------------------------------------------------- controller
            var intro = root.gameObject.AddComponent<TitleDeliveryIntro>();
            var so = new SerializedObject(intro);
            so.FindProperty("_box").objectReferenceValue = boxRt;
            so.FindProperty("_truck").objectReferenceValue = truckRt;
            so.FindProperty("_truckGroup").objectReferenceValue = truckGroup;
            so.FindProperty("_scanner").objectReferenceValue = scannerRt;
            so.FindProperty("_textRoot").objectReferenceValue = textRoot;
            so.FindProperty("_textFull").objectReferenceValue = textFull;
            so.FindProperty("_scanLine").objectReferenceValue = scanRt;
            so.FindProperty("_scanLineGroup").objectReferenceValue = scanGroup;
            SetArray(so.FindProperty("_letters"), letters);
            SetArray(so.FindProperty("_rings"), rings);
            SetArray(so.FindProperty("_dustPool"), dustPool);
            so.ApplyModifiedPropertiesWithoutUndo();

            Directory.CreateDirectory(PrefabFolder);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root.gameObject, PrefabPath, InteractionMode.AutomatedAction);

            BuildReplayButton(canvasGo.transform, intro);
            EnsureEventSystem();

            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            Debug.Log("[TitleDelivery] Built " + ScenePath + " and " + PrefabPath);
        }

        // ------------------------------------------------------------------ text (single sprite → masked letters)

        private static RectTransform BuildText(RectTransform root, Sprite text, Vector2 canvasSize,
            out CanvasGroup[] letters, out GameObject textFull)
        {
            Rect r = text.rect;
            var textRoot = CreateUI("Text", root);
            textRoot.sizeDelta = r.size;
            textRoot.anchoredPosition = r.center - canvasSize * 0.5f;

            var full = CreateUI("TextFull", textRoot);
            StretchFull(full);
            AddImage(full, text, Color.white);
            textFull = full.gameObject;

            // Slice boundaries in sprite-local px (0 = left edge of the sprite rect).
            var edges = new float[LetterCutsPx.Length + 2];
            edges[0] = 0f;
            for (int i = 0; i < LetterCutsPx.Length; i++) edges[i + 1] = LetterCutsPx[i] - r.x;
            edges[edges.Length - 1] = r.width;

            int count = edges.Length - 1;
            letters = new CanvasGroup[count];
            for (int i = 0; i < count; i++)
            {
                float x0 = edges[i];
                float x1 = Mathf.Min(r.width, edges[i + 1] + (i < count - 1 ? LetterOverlapPx : 0f));
                float centerX = (x0 + x1) * 0.5f - r.width * 0.5f;

                var slice = CreateUI("Letter_" + i, textRoot);
                slice.sizeDelta = new Vector2(x1 - x0, r.height);
                slice.anchoredPosition = new Vector2(centerX, 0f);
                slice.gameObject.AddComponent<RectMask2D>();
                letters[i] = slice.gameObject.AddComponent<CanvasGroup>();

                var img = CreateUI("Image", slice);
                img.sizeDelta = r.size;
                img.anchoredPosition = new Vector2(-centerX, 0f);
                AddImage(img, text, Color.white);
            }

            return textRoot;
        }

        private static void BuildReplayButton(Transform canvas, TitleDeliveryIntro intro)
        {
            var btn = CreateUI("Btn_Replay", canvas);
            btn.anchorMin = btn.anchorMax = new Vector2(0.5f, 0f);
            btn.pivot = new Vector2(0.5f, 0f);
            btn.sizeDelta = new Vector2(260f, 84f);
            btn.anchoredPosition = new Vector2(0f, 48f);
            var img = btn.gameObject.AddComponent<Image>();
            img.color = Hex("#B4520E");
            var button = btn.gameObject.AddComponent<Button>();
            UnityEventTools.AddPersistentListener(button.onClick, intro.Replay);

            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            var label = CreateUI("Label", btn);
            StretchFull(label);
            var tmp = label.gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) tmp.font = font;
            tmp.text = "다시 재생";
            tmp.fontSize = 36f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = Hex("#FFE7A8");
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.raycastTarget = false;
        }

        // ------------------------------------------------------------------ FX textures

        private static void EnsureFxTextures(out Sprite dust, out Sprite ring, out Sprite scanLine)
        {
            Directory.CreateDirectory(FxFolder);

            WriteTexture(DustTexPath, 128, 128, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Clamp01((1f - r) / 0.35f);
                return new Color(1f, 1f, 1f, a * a * (3f - 2f * a));
            });

            WriteTexture(RingTexPath, 256, 256, (u, v) =>
            {
                float r = Mathf.Sqrt(u * u + v * v);
                float d = Mathf.Abs(r - 0.88f);
                float a = Mathf.Clamp01((0.06f - d) / 0.02f);
                return new Color(1f, 1f, 1f, a);
            });

            WriteTexture(ScanLineTexPath, 256, 64, (u, v) =>
            {
                float ends = Mathf.Clamp01((1f - Mathf.Abs(u)) / 0.08f);
                float core = Mathf.Clamp01((0.12f - Mathf.Abs(v)) / 0.05f);
                float glow = Mathf.Exp(-v * v * 18f) * 0.55f;
                Color red = new Color(1f, 0.23f, 0.19f);
                Color hot = new Color(1f, 0.82f, 0.80f);
                Color c = Color.Lerp(red, hot, core);
                return new Color(c.r, c.g, c.b, Mathf.Clamp01(Mathf.Max(core, glow)) * ends);
            });

            AssetDatabase.Refresh();
            foreach (var p in new[] { DustTexPath, RingTexPath, ScanLineTexPath }) ConfigureSpriteImporter(p);

            dust = AssetDatabase.LoadAssetAtPath<Sprite>(DustTexPath);
            ring = AssetDatabase.LoadAssetAtPath<Sprite>(RingTexPath);
            scanLine = AssetDatabase.LoadAssetAtPath<Sprite>(ScanLineTexPath);
        }

        /// <summary>Writes a procedural PNG; the callback gets u,v in [-1,1].</summary>
        private static void WriteTexture(string path, int w, int h, Func<float, float, Color> pixel)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w * 2f - 1f;
                float v = (y + 0.5f) / h * 2f - 1f;
                px[y * w + x] = pixel(u, v);
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
        }

        private static void ConfigureSpriteImporter(string path)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return;
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
        }

        // ------------------------------------------------------------------ helpers

        private static Sprite LoadSprite(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
        }

        /// <summary>Places a layer image exactly where its sprite rect sits on the shared canvas.</summary>
        private static RectTransform PlaceLayer(string name, Transform parent, Sprite sprite, Vector2 canvasSize, Vector2 pivot)
        {
            var rt = CreateUI(name, parent);
            rt.pivot = pivot;
            rt.sizeDelta = sprite.rect.size;
            rt.anchoredPosition = sprite.rect.position + Vector2.Scale(pivot, sprite.rect.size) - canvasSize * 0.5f;
            AddImage(rt, sprite, Color.white);
            return rt;
        }

        private static Image AddImage(RectTransform rt, Sprite sprite, Color color)
        {
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            return img;
        }

        private static RectTransform CreateUI(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            return rt;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        private static void SetArray(SerializedProperty prop, UnityEngine.Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        private static void EnsureEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModule != null) go.AddComponent(inputModule);
            else go.AddComponent<StandaloneInputModule>();
        }

        private static void RegisterInBuildSettings(string path)
        {
            var scenes = EditorBuildSettings.scenes.ToList();
            if (scenes.Any(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out Color c);
            return c;
        }
    }
}
