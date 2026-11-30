using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEditor.U2D;
using UnityEditor.U2D.Sprites;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.U2D;
using UnityEngine.U2D.Animation;
using UnityEngine.UI;
using UISample.Common;

namespace UISample.TitleLogo.Editor
{
    public static class TitleLogoSceneBuilder
    {
        private const string ArtRoot = "Assets/UI샘플/TitleLogo";
        private const string CharactorRoot = "Assets/UI샘플/TitleLogo/Charactor";
        private const string BgHorizontalPath = ArtRoot + "/TitleBGHorizontal.png";
        private const string BgVerticalPath = ArtRoot + "/TitleBGVertical.png";
        private const string SingleCharPath = ArtRoot + "/TitleCharactor.png";
        private const string AtlasPath = ArtRoot + "/TitleLogo.spriteatlasv2";

        private const string AnimFolder = "Assets/Animations/TitleLogo";
        private const string ClipPath = AnimFolder + "/TitleCharacter_StretchLoop.anim";
        private const string ControllerPath = AnimFolder + "/TitleCharacter.controller";
        private const string SingleClipPath = AnimFolder + "/TitleCharacterSingle_StretchLoop.anim";
        private const string SingleControllerPath = AnimFolder + "/TitleCharacterSingle.controller";

        private const string PrefabFolder = "Assets/Prefabs/TitleLogo";
        private const string PrefabPath = PrefabFolder + "/TitleCharacterSkeleton.prefab";
        private const string SinglePrefabPath = PrefabFolder + "/TitleCharacterSingle.prefab";

        private const string ScenePath = "Assets/Scenes/TitleLogoScene.unity";

        private const string FontPath = "Assets/Fonts/MALGUN SDF.asset";
        private const string RoundedRectPath = "Assets/Generated/ToastMessage/RoundedRect.png";
        private const string RoundedRectOutlinePath = "Assets/Generated/ToastMessage/RoundedRectOutline.png";

        private const float PixelsPerUnit = 100f;
        private const float LoopDuration = 1.30f;
        private static readonly Vector3 InitialCharacterPosition = new Vector3(0f, -4.25f, 0f);
        private static readonly Vector3 InitialCharacterScale = new Vector3(0.36f, 0.36f, 1f);

        private enum PivotAnchorKind
        {
            TorsoCore,
            NeckBottom,
            EarBase,
            ShoulderLeft,
            ShoulderRight,
            HipTop,
            PackageBottom
        }

        private struct PartSpec
        {
            public string Name;
            public string BoneName;
            public string ParentBoneName;
            public int SortingOrder;
            public PivotAnchorKind PivotKind;
        }

        private struct PartMetrics
        {
            public Sprite Sprite;
            public int Width;
            public int Height;
            public int MinX;
            public int MaxX;
            public int MinY;
            public int MaxY;
            public Vector2 PivotNormalized;
            public Vector3 RestWorldPos;
        }

        private static readonly PartSpec[] PartSpecs =
        {
            new PartSpec { Name = "Body", BoneName = "Bone_Torso", ParentBoneName = "Bone_Root", SortingOrder = 4, PivotKind = PivotAnchorKind.TorsoCore },
            new PartSpec { Name = "Head", BoneName = "Bone_Neck", ParentBoneName = "Bone_Torso", SortingOrder = 5, PivotKind = PivotAnchorKind.NeckBottom },
            new PartSpec { Name = "Ear", BoneName = "Bone_Ear", ParentBoneName = "Bone_Neck", SortingOrder = 2, PivotKind = PivotAnchorKind.EarBase },
            new PartSpec { Name = "leftArm", BoneName = "Bone_Shoulder_L", ParentBoneName = "Bone_Torso", SortingOrder = 6, PivotKind = PivotAnchorKind.ShoulderLeft },
            new PartSpec { Name = "rightArm", BoneName = "Bone_Shoulder_R", ParentBoneName = "Bone_Torso", SortingOrder = 3, PivotKind = PivotAnchorKind.ShoulderRight },
            new PartSpec { Name = "leftLeg", BoneName = "Bone_Hip_L", ParentBoneName = "Bone_Torso", SortingOrder = 2, PivotKind = PivotAnchorKind.HipTop },
            new PartSpec { Name = "rightLeg", BoneName = "Bone_Hip_R", ParentBoneName = "Bone_Torso", SortingOrder = 1, PivotKind = PivotAnchorKind.HipTop },
            new PartSpec { Name = "Package", BoneName = "Bone_Package", ParentBoneName = "Bone_Torso", SortingOrder = 7, PivotKind = PivotAnchorKind.PackageBottom }
        };

        [MenuItem("Tools/UI Showcase/Setup TitleLogoScene")]
        public static void SetupTitleLogoScene()
        {
            EnsureFolders();

            // 1. Configure Background Textures & Character Part Sprites
            ConfigureBackgroundImporter(BgHorizontalPath);
            ConfigureBackgroundImporter(BgVerticalPath);

            var metricsMap = new Dictionary<string, PartMetrics>(StringComparer.Ordinal);
            for (int i = 0; i < PartSpecs.Length; i++)
            {
                PartSpec spec = PartSpecs[i];
                string assetPath = $"{CharactorRoot}/{spec.Name}.png";
                PartMetrics metrics = ConfigurePartSpriteAndComputeMetrics(assetPath, spec.PivotKind);
                if (metrics.Sprite == null)
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to load sprite at {assetPath}");
                    return;
                }
                metricsMap[spec.Name] = metrics;
            }

            ConfigureSpriteAtlas();

            // 2. Compute Bone_Root pivot at ground level (feet bottom) centered under Body X
            PartMetrics bodyMetrics = metricsMap["Body"];
            PartMetrics leftLegMetrics = metricsMap["leftLeg"];
            PartMetrics rightLegMetrics = metricsMap["rightLeg"];

            int groundMinY = Mathf.Min(leftLegMetrics.MinY, rightLegMetrics.MinY);
            float rootPivotX = bodyMetrics.PivotNormalized.x;
            float rootPivotY = (float)groundMinY / bodyMetrics.Height;

            // Update RestWorldPos relative to Bone_Root
            var keys = new List<string>(metricsMap.Keys);
            foreach (string key in keys)
            {
                PartMetrics m = metricsMap[key];
                float worldW = m.Width / PixelsPerUnit;
                float worldH = m.Height / PixelsPerUnit;
                m.RestWorldPos = new Vector3(
                    (m.PivotNormalized.x - rootPivotX) * worldW,
                    (m.PivotNormalized.y - rootPivotY) * worldH,
                    0f
                );
                metricsMap[key] = m;
            }

            // 3. Build Scene & Prefab
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = CreateCamera();
            Sprite bgHorizSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgHorizontalPath);
            Sprite bgVertSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgVerticalPath);

            SpriteRenderer bgHorizRenderer = CreateBackgroundObject("TitleBGHorizontal", bgHorizSprite);
            SpriteRenderer bgVertRenderer = CreateBackgroundObject("TitleBGVertical", bgVertSprite);

            GameObject skeletonRoot = BuildSkeletonHierarchy(metricsMap, out Dictionary<string, Transform> boneMap);

            // 4. Create AnimationClip & AnimatorController
            AnimationClip clip = CreateStretchLoopClip(boneMap);
            AnimatorController controller = CreateOrUpdateAnimatorController(ControllerPath, clip);

            Animator animator = skeletonRoot.GetComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            SpriteAtlas atlas = AssetDatabase.LoadAssetAtPath<SpriteAtlas>(AtlasPath);
            TitleSkeletonController skeletonController = skeletonRoot.GetComponent<TitleSkeletonController>();
            SerializedObject skelSo = new SerializedObject(skeletonController);
            skelSo.FindProperty("_animator").objectReferenceValue = animator;
            skelSo.FindProperty("_sortingGroup").objectReferenceValue = skeletonRoot.GetComponent<SortingGroup>();
            skelSo.FindProperty("_spriteAtlas").objectReferenceValue = atlas;
            skelSo.ApplyModifiedPropertiesWithoutUndo();

            // Save Segmented Prefab & connect scene instance
            PrefabUtility.SaveAsPrefabAssetAndConnect(
                skeletonRoot,
                PrefabPath,
                InteractionMode.AutomatedAction
            );
            skeletonRoot.transform.position = InitialCharacterPosition;
            skeletonRoot.transform.localScale = InitialCharacterScale;

            // 4b. Configure & Rig Single-Image 2D Skeleton (TitleCharactor.png -> TitleCharacterSingle.prefab)
            Sprite singleSprite = ConfigureAndRigSingleCharacterSprite(SingleCharPath);
            if (singleSprite == null)
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Failed to configure single character sprite at {SingleCharPath}");
                return;
            }

            GameObject singleRoot = BuildSingleSkeletonHierarchy(singleSprite, out Dictionary<string, Transform> singleBoneMap);
            AnimationClip singleClip = CreateSingleStretchLoopClip(singleBoneMap);
            AnimatorController singleController = CreateOrUpdateAnimatorController(SingleControllerPath, singleClip);

            Animator singleAnimator = singleRoot.GetComponent<Animator>();
            singleAnimator.runtimeAnimatorController = singleController;

            TitleSkeletonController singleSkelController = singleRoot.GetComponent<TitleSkeletonController>();
            SerializedObject singleSkelSo = new SerializedObject(singleSkelController);
            singleSkelSo.FindProperty("_animator").objectReferenceValue = singleAnimator;
            singleSkelSo.FindProperty("_sortingGroup").objectReferenceValue = singleRoot.GetComponent<SortingGroup>();
            singleSkelSo.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAssetAndConnect(
                singleRoot,
                SinglePrefabPath,
                InteractionMode.AutomatedAction
            );
            singleRoot.transform.position = InitialCharacterPosition;
            singleRoot.transform.localScale = InitialCharacterScale;
            singleRoot.SetActive(false);

            // 5. EventSystem & BackToMainCanvas (with Mode Toggle Button)
            EnsureEventSystem();
            CreateBackToMainCanvas(out Button modeToggleButton, out TMP_Text modeToggleLabel);

            // 6. Setup Responsive Layout Controller
            GameObject layoutGo = new GameObject("TitleLayoutController");
            TitleResponsiveLayout responsiveLayout = layoutGo.AddComponent<TitleResponsiveLayout>();
            SerializedObject layoutSo = new SerializedObject(responsiveLayout);
            layoutSo.FindProperty("_targetCamera").objectReferenceValue = cam;
            layoutSo.FindProperty("_bgHorizontal").objectReferenceValue = bgHorizRenderer;
            layoutSo.FindProperty("_bgVertical").objectReferenceValue = bgVertRenderer;
            layoutSo.FindProperty("_segmentedCharacter").objectReferenceValue = skeletonRoot.transform;
            layoutSo.FindProperty("_singleCharacter").objectReferenceValue = singleRoot.transform;
            layoutSo.FindProperty("_useSingleCharacter").boolValue = false;
            layoutSo.FindProperty("_modeToggleButton").objectReferenceValue = modeToggleButton;
            layoutSo.FindProperty("_modeToggleLabel").objectReferenceValue = modeToggleLabel;
            layoutSo.ApplyModifiedPropertiesWithoutUndo();

            responsiveLayout.ApplyLayout();

            // 7. Save Scene & Register in BuildSettings
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, ScenePath);
            RegisterSceneInBuildSettings(ScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[TitleLogoSceneBuilder] Setup complete! Prefabs: {PrefabPath}, {SinglePrefabPath}, Scene: {ScenePath}");
        }

        private static void EnsureFolders()
        {
            CreateFolderIfNeeded("Assets/Animations");
            CreateFolderIfNeeded(AnimFolder);
            CreateFolderIfNeeded("Assets/Prefabs");
            CreateFolderIfNeeded(PrefabFolder);
            CreateFolderIfNeeded("Assets/Scenes");
        }

        private static void CreateFolderIfNeeded(string folderPath)
        {
            if (AssetDatabase.IsValidFolder(folderPath)) return;
            string parent = Path.GetDirectoryName(folderPath)?.Replace('\\', '/');
            string leaf = Path.GetFileName(folderPath);
            if (!string.IsNullOrEmpty(parent) && !string.IsNullOrEmpty(leaf))
            {
                AssetDatabase.CreateFolder(parent, leaf);
            }
        }

        private static void ConfigureBackgroundImporter(string assetPath)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;

            bool changed = false;
            if (importer.textureType != TextureImporterType.Sprite)
            {
                importer.textureType = TextureImporterType.Sprite;
                changed = true;
            }
            if (importer.spriteImportMode != SpriteImportMode.Single)
            {
                importer.spriteImportMode = SpriteImportMode.Single;
                changed = true;
            }
            if (!importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = true;
                changed = true;
            }
            if (importer.mipmapEnabled)
            {
                importer.mipmapEnabled = false;
                changed = true;
            }
            if (importer.maxTextureSize < 4096)
            {
                importer.maxTextureSize = 4096;
                changed = true;
            }
            if (!Mathf.Approximately(importer.spritePixelsPerUnit, PixelsPerUnit))
            {
                importer.spritePixelsPerUnit = PixelsPerUnit;
                changed = true;
            }

            if (changed)
            {
                importer.SaveAndReimport();
            }
        }

        private static PartMetrics ConfigurePartSpriteAndComputeMetrics(string assetPath, PivotAnchorKind pivotKind)
        {
            var metrics = new PartMetrics();
            if (!File.Exists(assetPath))
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Missing file: {assetPath}");
                return metrics;
            }

            byte[] pngBytes = File.ReadAllBytes(assetPath);
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tempTex.LoadImage(pngBytes))
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to decode PNG: {assetPath}");
                    return metrics;
                }

                int w = tempTex.width;
                int h = tempTex.height;
                Color32[] pixels = tempTex.GetPixels32();

                int minX = w;
                int maxX = -1;
                int minY = h;
                int maxY = -1;

                for (int y = 0; y < h; y++)
                {
                    int rowOffset = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (pixels[rowOffset + x].a > 8)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }

                if (maxX < minX || maxY < minY)
                {
                    minX = 0;
                    maxX = w - 1;
                    minY = 0;
                    maxY = h - 1;
                }

                Vector2 pivotPx = ComputeJointPivotPx(minX, maxX, minY, maxY, pivotKind);
                Vector2 pivotNorm = new Vector2(pivotPx.x / w, pivotPx.y / h);

                var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null)
                {
                    importer.textureType = TextureImporterType.Sprite;
                    importer.spriteImportMode = SpriteImportMode.Single;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.maxTextureSize = 4096;
                    importer.textureCompression = TextureImporterCompression.Uncompressed;

                    var settings = new TextureImporterSettings();
                    importer.ReadTextureSettings(settings);
                    settings.spriteMode = (int)SpriteImportMode.Single;
                    settings.spriteAlignment = (int)SpriteAlignment.Custom;
                    settings.spritePivot = pivotNorm;
                    settings.spritePixelsPerUnit = PixelsPerUnit;
                    settings.spriteGenerateFallbackPhysicsShape = false;
                    importer.SetTextureSettings(settings);

                    importer.SaveAndReimport();
                }

                metrics.Sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
                metrics.Width = w;
                metrics.Height = h;
                metrics.MinX = minX;
                metrics.MaxX = maxX;
                metrics.MinY = minY;
                metrics.MaxY = maxY;
                metrics.PivotNormalized = pivotNorm;
                return metrics;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTex);
            }
        }

        private static Vector2 ComputeJointPivotPx(int minX, int maxX, int minY, int maxY, PivotAnchorKind kind)
        {
            float boxW = Mathf.Max(1f, maxX - minX);
            float boxH = Mathf.Max(1f, maxY - minY);
            float centerX = (minX + maxX) * 0.5f;
            float centerY = (minY + maxY) * 0.5f;

            switch (kind)
            {
                case PivotAnchorKind.TorsoCore:
                    return new Vector2(centerX, minY + boxH * 0.25f);
                case PivotAnchorKind.NeckBottom:
                    return new Vector2(centerX, minY + boxH * 0.20f);
                case PivotAnchorKind.EarBase:
                    return new Vector2(centerX, minY + boxH * 0.28f);
                case PivotAnchorKind.ShoulderLeft:
                    return new Vector2(minX + boxW * 0.24f, maxY - boxH * 0.25f);
                case PivotAnchorKind.ShoulderRight:
                    return new Vector2(maxX - boxW * 0.24f, maxY - boxH * 0.25f);
                case PivotAnchorKind.HipTop:
                    return new Vector2(centerX, maxY - boxH * 0.12f);
                case PivotAnchorKind.PackageBottom:
                    return new Vector2(centerX, minY + boxH * 0.12f);
                default:
                    return new Vector2(centerX, centerY);
            }
        }

        private static void ConfigureSpriteAtlas()
        {
            var atlasImporter = AssetImporter.GetAtPath(AtlasPath) as SpriteAtlasImporter;
            if (atlasImporter == null) return;

            var platformSettings = atlasImporter.GetPlatformSettings("DefaultTexturePlatform");
            if (platformSettings.maxTextureSize < 4096)
            {
                platformSettings.maxTextureSize = 4096;
                atlasImporter.SetPlatformSettings(platformSettings);
            }

            var packing = atlasImporter.packingSettings;
            packing.enableRotation = false;
            packing.enableTightPacking = false;
            atlasImporter.packingSettings = packing;
            atlasImporter.SaveAndReimport();
        }

        private static Camera CreateCamera()
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 0f, -10f);

            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 5f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.54f, 0.77f, 0.96f, 1f);
            camGo.AddComponent<AudioListener>();
            return cam;
        }

        private static SpriteRenderer CreateBackgroundObject(string name, Sprite sprite)
        {
            var go = new GameObject(name);
            go.transform.position = new Vector3(0f, 0f, 5f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = -100;
            return sr;
        }

        private static GameObject BuildSkeletonHierarchy(
            Dictionary<string, PartMetrics> metricsMap,
            out Dictionary<string, Transform> boneMap)
        {
            boneMap = new Dictionary<string, Transform>(StringComparer.Ordinal);

            var root = new GameObject("TitleCharacterSkeleton");
            root.AddComponent<Animator>();
            var sg = root.AddComponent<SortingGroup>();
            sg.sortingOrder = 10;
            root.AddComponent<TitleSkeletonController>();

            var boneRoot = CreateBone("Bone_Root", root.transform, Vector3.zero, boneMap);

            // Create bones in dependency order
            for (int i = 0; i < PartSpecs.Length; i++)
            {
                PartSpec spec = PartSpecs[i];
                Transform parentBone = boneMap[spec.ParentBoneName];
                Vector3 parentWorldPos = GetParentBoneRestWorldPos(spec.ParentBoneName, metricsMap);
                Vector3 partWorldPos = metricsMap[spec.Name].RestWorldPos;

                Transform bone = CreateBone(spec.BoneName, parentBone, partWorldPos - parentWorldPos, boneMap);

                var partGo = new GameObject(spec.Name);
                partGo.transform.SetParent(bone, false);
                partGo.transform.localPosition = Vector3.zero;
                partGo.transform.localRotation = Quaternion.identity;
                partGo.transform.localScale = Vector3.one;

                var sr = partGo.AddComponent<SpriteRenderer>();
                sr.sprite = metricsMap[spec.Name].Sprite;
                sr.sortingOrder = spec.SortingOrder;
            }

            return root;
        }

        private static Vector3 GetParentBoneRestWorldPos(string parentBoneName, Dictionary<string, PartMetrics> metricsMap)
        {
            if (parentBoneName == "Bone_Root") return Vector3.zero;
            for (int i = 0; i < PartSpecs.Length; i++)
            {
                if (PartSpecs[i].BoneName == parentBoneName)
                {
                    return metricsMap[PartSpecs[i].Name].RestWorldPos;
                }
            }
            return Vector3.zero;
        }

        private static Transform CreateBone(string name, Transform parent, Vector3 localPos, Dictionary<string, Transform> boneMap)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            boneMap[name] = go.transform;
            return go.transform;
        }

        private static AnimationClip CreateStretchLoopClip(Dictionary<string, Transform> boneMap)
        {
            var clip = new AnimationClip
            {
                name = "TitleCharacter_StretchLoop",
                frameRate = 60f,
                wrapMode = WrapMode.Loop
            };

            float t0 = 0f;
            float t1 = LoopDuration * 0.25f;
            float t2 = LoopDuration * 0.50f;
            float t3 = LoopDuration * 0.75f;
            float t4 = LoopDuration;

            // 1. Bone_Root: Volume-preserving Squash & Stretch around rest pivot
            string rootPath = "Bone_Root";
            SetPeriodicCurve(clip, rootPath, "m_LocalScale.x", new[] { (t0, 1.034f), (t1, 0.966f), (t2, 1.034f), (t3, 0.966f), (t4, 1.034f) });
            SetPeriodicCurve(clip, rootPath, "m_LocalScale.y", new[] { (t0, 0.9625f), (t1, 1.041f), (t2, 0.9625f), (t3, 1.041f), (t4, 0.9625f) });

            // 2. Bone_Torso: Slight joyful sway (scale kept at 1.0 to avoid seam mismatch)
            string torsoPath = "Bone_Root/Bone_Torso";
            SetPeriodicCurve(clip, torsoPath, "localEulerAnglesRaw.z", new[] { (t0, -0.6f), (t1, 0.0f), (t2, 0.6f), (t3, 0.0f), (t4, -0.6f) });

            // 3. Bone_Neck: Follow-through nod & tilt (scale kept at 1.0 to avoid seam mismatch)
            string neckPath = "Bone_Root/Bone_Torso/Bone_Neck";
            SetPeriodicCurve(clip, neckPath, "localEulerAnglesRaw.z", new[] { (t0, 0.9f), (t1, -0.25f), (t2, -0.9f), (t3, 0.25f), (t4, 0.9f) });

            // 4. Bone_Ear: Extra hair/ear follow-through
            string earPath = "Bone_Root/Bone_Torso/Bone_Neck/Bone_Ear";
            SetPeriodicCurve(clip, earPath, "localEulerAnglesRaw.z", new[] { (t0, -1.8f), (t1, 0.7f), (t2, 1.8f), (t3, -0.7f), (t4, -1.8f) });

            // 5. Arms: Box-supporting rhythm
            string armLPath = "Bone_Root/Bone_Torso/Bone_Shoulder_L";
            string armRPath = "Bone_Root/Bone_Torso/Bone_Shoulder_R";
            SetPeriodicCurve(clip, armLPath, "localEulerAnglesRaw.z", new[] { (t0, -1.4f), (t1, 1.0f), (t2, -1.4f), (t3, 1.0f), (t4, -1.4f) });
            SetPeriodicCurve(clip, armRPath, "localEulerAnglesRaw.z", new[] { (t0, 1.4f), (t1, -1.0f), (t2, 1.4f), (t3, -1.0f), (t4, 1.4f) });

            // 6. Legs: Light-footed bouncy swing (parented under Bone_Torso)
            string legLPath = "Bone_Root/Bone_Torso/Bone_Hip_L";
            string legRPath = "Bone_Root/Bone_Torso/Bone_Hip_R";
            SetPeriodicCurve(clip, legLPath, "localEulerAnglesRaw.z", new[] { (t0, -1.8f), (t1, 0.0f), (t2, 1.8f), (t3, 0.0f), (t4, -1.8f) });
            SetPeriodicCurve(clip, legRPath, "localEulerAnglesRaw.z", new[] { (t0, 1.8f), (t1, 0.0f), (t2, -1.8f), (t3, 0.0f), (t4, 1.8f) });

            // 7. Bone_Package: Subtle tilt + counter-compensated scale (~±1.0% effective deformation) inverting Bone_Root only
            string pkgPath = "Bone_Root/Bone_Torso/Bone_Package";
            float pkgSquashX = 1.010f / 1.034f;
            float pkgStretchX = 0.990f / 0.966f;
            float pkgSquashY = 0.990f / 0.9625f;
            float pkgStretchY = 1.010f / 1.041f;
            SetPeriodicCurve(clip, pkgPath, "localEulerAnglesRaw.z", new[] { (t0, -1.2f), (t1, 0.6f), (t2, 1.2f), (t3, -0.6f), (t4, -1.2f) });
            SetPeriodicCurve(clip, pkgPath, "m_LocalScale.x", new[] { (t0, pkgSquashX), (t1, pkgStretchX), (t2, pkgSquashX), (t3, pkgStretchX), (t4, pkgSquashX) });
            SetPeriodicCurve(clip, pkgPath, "m_LocalScale.y", new[] { (t0, pkgSquashY), (t1, pkgStretchY), (t2, pkgSquashY), (t3, pkgStretchY), (t4, pkgSquashY) });

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, ClipPath);
            return clip;
        }

        private static AnimatorController CreateOrUpdateAnimatorController(string controllerPath, AnimationClip clip)
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath);
            if (controller == null)
            {
                return AnimatorController.CreateAnimatorControllerAtPathWithClip(controllerPath, clip);
            }

            if (controller.layers == null || controller.layers.Length == 0)
            {
                controller.AddLayer("Base Layer");
            }

            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            stateMachine.anyStateTransitions = Array.Empty<AnimatorStateTransition>();
            stateMachine.entryTransitions = Array.Empty<AnimatorTransition>();

            if (stateMachine.states.Length > 0)
            {
                foreach (ChildAnimatorState childState in stateMachine.states)
                {
                    childState.state.transitions = Array.Empty<AnimatorStateTransition>();
                }

                AnimatorState defaultState = stateMachine.states[0].state;
                defaultState.motion = clip;
                stateMachine.defaultState = defaultState;
            }
            else
            {
                AnimatorState state = stateMachine.AddState(clip.name);
                state.motion = clip;
                stateMachine.defaultState = state;
            }

            EditorUtility.SetDirty(controller);
            return controller;
        }

        private static void SetPeriodicCurve(AnimationClip clip, string relativePath, string propertyName, (float time, float value)[] keys)
        {
            var keyframes = new Keyframe[keys.Length];
            for (int i = 0; i < keys.Length; i++)
            {
                keyframes[i] = new Keyframe(keys[i].time, keys[i].value);
            }

            var curve = new AnimationCurve(keyframes);
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Auto);
            }

            var binding = EditorCurveBinding.FloatCurve(relativePath, typeof(Transform), propertyName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        private static Sprite ConfigureAndRigSingleCharacterSprite(string assetPath)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Missing file: {assetPath}");
                return null;
            }

            int w, h, minX, maxX, minY, maxY;
            byte[] pngBytes = File.ReadAllBytes(assetPath);
            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tempTex.LoadImage(pngBytes))
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to decode PNG: {assetPath}");
                    return null;
                }

                w = tempTex.width;
                h = tempTex.height;
                Color32[] pixels = tempTex.GetPixels32();

                minX = w;
                maxX = -1;
                minY = h;
                maxY = -1;

                for (int y = 0; y < h; y++)
                {
                    int rowOffset = y * w;
                    for (int x = 0; x < w; x++)
                    {
                        if (pixels[rowOffset + x].a > 8)
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }

                if (maxX < minX || maxY < minY)
                {
                    minX = 0;
                    maxX = w - 1;
                    minY = 0;
                    maxY = h - 1;
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTex);
            }

            float centerX = (minX + maxX) * 0.5f;
            float boxW = Mathf.Max(1f, maxX - minX);
            float boxH = Mathf.Max(1f, maxY - minY);
            Vector2 pivotNorm = new Vector2(centerX / w, (float)minY / h);

            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null)
            {
                return null;
            }

            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 4096;
            importer.textureCompression = TextureImporterCompression.Uncompressed;

            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMode = (int)SpriteImportMode.Single;
            settings.spriteAlignment = (int)SpriteAlignment.Custom;
            settings.spritePivot = pivotNorm;
            settings.spritePixelsPerUnit = PixelsPerUnit;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            // Rig 2D Skeleton (Bones + Grid Mesh + BoneWeights) via SpriteDataProviderFactories
            var factory = new SpriteDataProviderFactories();
            factory.Init();
            ISpriteEditorDataProvider dataProvider = factory.GetSpriteEditorDataProviderFromObject(importer);
            dataProvider.InitSpriteEditorDataProvider();

            SpriteRect[] spriteRects = dataProvider.GetSpriteRects();
            if (spriteRects == null || spriteRects.Length == 0)
            {
                Debug.LogError($"[TitleLogoSceneBuilder] No SpriteRect found for {assetPath}");
                return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            }

            GUID spriteGuid = spriteRects[0].spriteID;
            var boneProvider = dataProvider.GetDataProvider<ISpriteBoneDataProvider>();
            var meshProvider = dataProvider.GetDataProvider<ISpriteMeshDataProvider>();

            if (boneProvider != null && meshProvider != null)
            {
                var bones = new List<SpriteBone>
                {
                    new SpriteBone
                    {
                        name = "Bone_Root",
                        guid = GUID.Generate().ToString(),
                        position = Vector3.zero,
                        rotation = Quaternion.identity,
                        length = boxH * 0.16f,
                        parentId = -1,
                        color = new Color32(255, 190, 90, 255)
                    },
                    new SpriteBone
                    {
                        name = "Bone_Legs",
                        guid = GUID.Generate().ToString(),
                        position = new Vector3(0f, boxH * 0.08f, 0f),
                        rotation = Quaternion.identity,
                        length = boxH * 0.20f,
                        parentId = 0,
                        color = new Color32(120, 220, 140, 255)
                    },
                    new SpriteBone
                    {
                        name = "Bone_Torso",
                        guid = GUID.Generate().ToString(),
                        position = new Vector3(0f, boxH * 0.28f, 0f),
                        rotation = Quaternion.identity,
                        length = boxH * 0.24f,
                        parentId = 0,
                        color = new Color32(100, 180, 255, 255)
                    },
                    new SpriteBone
                    {
                        name = "Bone_Head",
                        guid = GUID.Generate().ToString(),
                        position = new Vector3(0f, boxH * 0.24f, 0f),
                        rotation = Quaternion.identity,
                        length = boxH * 0.22f,
                        parentId = 2,
                        color = new Color32(255, 130, 180, 255)
                    },
                    new SpriteBone
                    {
                        name = "Bone_Package",
                        guid = GUID.Generate().ToString(),
                        position = new Vector3(-boxW * 0.03f, boxH * 0.44f, 0f),
                        rotation = Quaternion.identity,
                        length = boxH * 0.22f,
                        parentId = 2,
                        color = new Color32(240, 210, 90, 255)
                    }
                };
                boneProvider.SetBones(spriteGuid, bones);

                // Build a clean regular grid mesh over padded bounding box
                const int cols = 10;
                const int rows = 16;
                float pad = 24f;
                float gridMinX = Mathf.Max(0f, minX - pad);
                float gridMaxX = Mathf.Min(w, maxX + pad);
                float gridMinY = Mathf.Max(0f, minY - pad);
                float gridMaxY = Mathf.Min(h, maxY + pad);

                int vertCountX = cols + 1;
                int vertCountY = rows + 1;
                var vertices = new Vertex2DMetaData[vertCountX * vertCountY];

                for (int r = 0; r <= rows; r++)
                {
                    float ty = (float)r / rows;
                    float py = Mathf.Lerp(gridMinY, gridMaxY, ty);
                    float ny = Mathf.Clamp01((py - minY) / boxH);
                    BoneWeight bw = ComputeSingleCharacterBoneWeight(ny);

                    for (int c = 0; c <= cols; c++)
                    {
                        float tx = (float)c / cols;
                        float px = Mathf.Lerp(gridMinX, gridMaxX, tx);
                        int idx = r * vertCountX + c;
                        vertices[idx] = new Vertex2DMetaData
                        {
                            position = new Vector2(px, py),
                            boneWeight = bw
                        };
                    }
                }

                var indices = new int[cols * rows * 6];
                int triCursor = 0;
                for (int r = 0; r < rows; r++)
                {
                    for (int c = 0; c < cols; c++)
                    {
                        int v00 = r * vertCountX + c;
                        int v10 = v00 + 1;
                        int v01 = (r + 1) * vertCountX + c;
                        int v11 = v01 + 1;

                        indices[triCursor++] = v00;
                        indices[triCursor++] = v10;
                        indices[triCursor++] = v11;

                        indices[triCursor++] = v00;
                        indices[triCursor++] = v11;
                        indices[triCursor++] = v01;
                    }
                }

                var edgeList = new List<Vector2Int>(cols * 2 + rows * 2);
                for (int c = 0; c < cols; c++)
                {
                    edgeList.Add(new Vector2Int(c, c + 1));
                    int topRow = rows * vertCountX;
                    edgeList.Add(new Vector2Int(topRow + c + 1, topRow + c));
                }
                for (int r = 0; r < rows; r++)
                {
                    int rightCol = cols;
                    edgeList.Add(new Vector2Int(r * vertCountX + rightCol, (r + 1) * vertCountX + rightCol));
                    edgeList.Add(new Vector2Int((r + 1) * vertCountX, r * vertCountX));
                }

                meshProvider.SetVertices(spriteGuid, vertices);
                meshProvider.SetIndices(spriteGuid, indices);
                meshProvider.SetEdges(spriteGuid, edgeList.ToArray());

                dataProvider.Apply();
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static BoneWeight ComputeSingleCharacterBoneWeight(float ny)
        {
            int b0;
            int b1;
            float t;

            if (ny < 0.16f)
            {
                b0 = 0; // Bone_Root
                b1 = 1; // Bone_Legs
                t = Mathf.InverseLerp(0.00f, 0.16f, ny);
            }
            else if (ny < 0.38f)
            {
                b0 = 1; // Bone_Legs
                b1 = 2; // Bone_Torso
                t = Mathf.InverseLerp(0.16f, 0.38f, ny);
            }
            else if (ny < 0.66f)
            {
                b0 = 2; // Bone_Torso
                b1 = 3; // Bone_Head
                t = Mathf.InverseLerp(0.38f, 0.66f, ny);
            }
            else
            {
                b0 = 3; // Bone_Head
                b1 = 4; // Bone_Package
                t = Mathf.InverseLerp(0.66f, 0.92f, ny);
            }

            float w1 = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
            float w0 = 1f - w1;
            return new BoneWeight
            {
                boneIndex0 = b0,
                weight0 = w0,
                boneIndex1 = b1,
                weight1 = w1
            };
        }

        private static GameObject BuildSingleSkeletonHierarchy(
            Sprite singleSprite,
            out Dictionary<string, Transform> boneMap)
        {
            boneMap = new Dictionary<string, Transform>(StringComparer.Ordinal);

            var root = new GameObject("TitleCharacterSingle");
            root.AddComponent<Animator>();
            var sg = root.AddComponent<SortingGroup>();
            sg.sortingOrder = 10;
            root.AddComponent<TitleSkeletonController>();

            var sr = root.AddComponent<SpriteRenderer>();
            sr.sprite = singleSprite;
            sr.sortingOrder = 4;

            var spriteSkin = root.AddComponent<SpriteSkin>();
            SpriteBone[] spriteBones = singleSprite.GetBones();

            if (spriteBones != null && spriteBones.Length > 0)
            {
                var boneTransforms = new Transform[spriteBones.Length];
                for (int i = 0; i < spriteBones.Length; i++)
                {
                    SpriteBone sb = spriteBones[i];
                    Transform parent = sb.parentId >= 0 && sb.parentId < i
                        ? boneTransforms[sb.parentId]
                        : root.transform;

                    var boneGo = new GameObject(sb.name);
                    boneGo.transform.SetParent(parent, false);
                    boneGo.transform.localPosition = sb.position;
                    boneGo.transform.localRotation = sb.rotation;
                    boneGo.transform.localScale = Vector3.one;

                    boneTransforms[i] = boneGo.transform;
                    boneMap[sb.name] = boneGo.transform;
                }

                spriteSkin.SetRootBone(boneTransforms[0]);
                spriteSkin.SetBoneTransforms(boneTransforms);
                spriteSkin.autoRebind = true;
            }
            else
            {
                Debug.LogWarning("[TitleLogoSceneBuilder] Single character sprite has no SpriteBones; creating fallback Bone_Root.");
                CreateBone("Bone_Root", root.transform, Vector3.zero, boneMap);
            }

            return root;
        }

        private static AnimationClip CreateSingleStretchLoopClip(Dictionary<string, Transform> boneMap)
        {
            var clip = new AnimationClip
            {
                name = "TitleCharacterSingle_StretchLoop",
                frameRate = 60f,
                wrapMode = WrapMode.Loop
            };

            float t0 = 0f;
            float t1 = LoopDuration * 0.25f;
            float t2 = LoopDuration * 0.50f;
            float t3 = LoopDuration * 0.75f;
            float t4 = LoopDuration;

            // 1. Bone_Root: Volume-preserving Squash & Stretch around rest pivot
            string rootPath = "Bone_Root";
            SetPeriodicCurve(clip, rootPath, "m_LocalScale.x", new[] { (t0, 1.0225f), (t1, 0.9775f), (t2, 1.0225f), (t3, 0.9775f), (t4, 1.0225f) });
            SetPeriodicCurve(clip, rootPath, "m_LocalScale.y", new[] { (t0, 0.975f), (t1, 1.0275f), (t2, 0.975f), (t3, 1.0275f), (t4, 0.975f) });

            // 2. Bone_Legs: Subtle knee-bend squash
            string legsPath = "Bone_Root/Bone_Legs";
            SetPeriodicCurve(clip, legsPath, "localEulerAnglesRaw.z", new[] { (t0, -0.9f), (t1, 0.0f), (t2, 0.9f), (t3, 0.0f), (t4, -0.9f) });
            SetPeriodicCurve(clip, legsPath, "m_LocalScale.y", new[] { (t0, 0.980f), (t1, 1.020f), (t2, 0.980f), (t3, 1.020f), (t4, 0.980f) });

            // 3. Bone_Torso: Secondary squash & stretch + joyful sway
            string torsoPath = "Bone_Root/Bone_Torso";
            SetPeriodicCurve(clip, torsoPath, "m_LocalScale.x", new[] { (t0, 1.015f), (t1, 0.985f), (t2, 1.015f), (t3, 0.985f), (t4, 1.015f) });
            SetPeriodicCurve(clip, torsoPath, "m_LocalScale.y", new[] { (t0, 0.985f), (t1, 1.0175f), (t2, 0.985f), (t3, 1.0175f), (t4, 0.985f) });
            SetPeriodicCurve(clip, torsoPath, "localEulerAnglesRaw.z", new[] { (t0, -1.0f), (t1, 0.0f), (t2, 1.0f), (t3, 0.0f), (t4, -1.0f) });

            // 4. Bone_Head: Follow-through nod & tilt
            string headPath = "Bone_Root/Bone_Torso/Bone_Head";
            SetPeriodicCurve(clip, headPath, "localEulerAnglesRaw.z", new[] { (t0, 1.25f), (t1, -0.25f), (t2, -1.25f), (t3, 0.25f), (t4, 1.25f) });
            SetPeriodicCurve(clip, headPath, "m_LocalScale.y", new[] { (t0, 1.010f), (t1, 0.990f), (t2, 1.010f), (t3, 0.990f), (t4, 1.010f) });

            // 5. Bone_Package: Subtle tilt + counter-compensated scale (~±0.4% effective deformation, near-rigid) around rest pivot
            string pkgPath = "Bone_Root/Bone_Torso/Bone_Package";
            float pkgSquashX = 1.004f / (1.0225f * 1.015f);
            float pkgStretchX = 0.996f / (0.9775f * 0.985f);
            float pkgSquashY = 0.996f / (0.975f * 0.985f);
            float pkgStretchY = 1.004f / (1.0275f * 1.0175f);
            SetPeriodicCurve(clip, pkgPath, "localEulerAnglesRaw.z", new[] { (t0, -0.9f), (t1, 0.45f), (t2, 0.9f), (t3, -0.45f), (t4, -0.9f) });
            SetPeriodicCurve(clip, pkgPath, "m_LocalScale.x", new[] { (t0, pkgSquashX), (t1, pkgStretchX), (t2, pkgSquashX), (t3, pkgStretchX), (t4, pkgSquashX) });
            SetPeriodicCurve(clip, pkgPath, "m_LocalScale.y", new[] { (t0, pkgSquashY), (t1, pkgStretchY), (t2, pkgSquashY), (t3, pkgStretchY), (t4, pkgSquashY) });

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            AssetDatabase.CreateAsset(clip, SingleClipPath);
            return clip;
        }

        private static void EnsureEventSystem()
        {
            if (UnityEngine.Object.FindFirstObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            var inputModule = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
            if (inputModule != null) go.AddComponent(inputModule);
            else go.AddComponent<StandaloneInputModule>();
        }

        private static void CreateBackToMainCanvas(out Button modeToggleButton, out TMP_Text modeToggleLabel)
        {
            TMP_FontAsset font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            Sprite roundedFill = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedRectPath);
            Sprite roundedOutline = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedRectOutlinePath);

            var canvasGo = new GameObject("BackToMainCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var backComp = canvasGo.AddComponent<BackToMainButton>();

            Button backBtn = CreateCornerButton(
                canvasGo.transform,
                "Btn_BackToMain",
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(24f, -24f),
                new Vector2(142f, 40f),
                "< 메인으로",
                font,
                roundedFill,
                roundedOutline,
                out _);

            var so = new SerializedObject(backComp);
            so.FindProperty("_button").objectReferenceValue = backBtn;
            so.FindProperty("_mainSceneName").stringValue = "MainScene";
            so.ApplyModifiedPropertiesWithoutUndo();

            modeToggleButton = CreateCornerButton(
                canvasGo.transform,
                "Btn_CharacterModeToggle",
                new Vector2(1f, 1f),
                new Vector2(1f, 1f),
                new Vector2(-24f, -24f),
                new Vector2(260f, 40f),
                "분할 스켈레톤 (Segmented)",
                font,
                roundedFill,
                roundedOutline,
                out modeToggleLabel);
        }

        private static Button CreateCornerButton(
            Transform parent,
            string name,
            Vector2 anchor,
            Vector2 pivot,
            Vector2 anchoredPosition,
            Vector2 sizeDelta,
            string labelText,
            TMP_FontAsset font,
            Sprite roundedFill,
            Sprite roundedOutline,
            out TMP_Text labelComponent)
        {
            var btnGo = new GameObject(name, typeof(RectTransform));
            btnGo.transform.SetParent(parent, false);
            var btnRect = btnGo.GetComponent<RectTransform>();
            btnRect.anchorMin = anchor;
            btnRect.anchorMax = anchor;
            btnRect.pivot = pivot;
            btnRect.anchoredPosition = anchoredPosition;
            btnRect.sizeDelta = sizeDelta;

            var bgImg = btnGo.AddComponent<Image>();
            bgImg.sprite = roundedFill;
            bgImg.type = roundedFill != null ? Image.Type.Sliced : Image.Type.Simple;
            bgImg.color = new Color(1f, 0.992f, 0.973f, 1f);

            if (roundedOutline != null)
            {
                var borderGo = new GameObject("Border", typeof(RectTransform));
                borderGo.transform.SetParent(btnRect, false);
                var borderRect = borderGo.GetComponent<RectTransform>();
                borderRect.anchorMin = Vector2.zero;
                borderRect.anchorMax = Vector2.one;
                borderRect.offsetMin = Vector2.zero;
                borderRect.offsetMax = Vector2.zero;
                var borderImg = borderGo.AddComponent<Image>();
                borderImg.sprite = roundedOutline;
                borderImg.type = Image.Type.Sliced;
                borderImg.color = new Color(0.839f, 0.788f, 0.706f, 1f);
                borderImg.raycastTarget = false;
            }

            var btn = btnGo.AddComponent<Button>();
            btn.targetGraphic = bgImg;

            var textGo = new GameObject("Text", typeof(RectTransform));
            textGo.transform.SetParent(btnRect, false);
            var textRect = textGo.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(8f, 0f);
            textRect.offsetMax = new Vector2(-8f, 0f);

            var tmp = textGo.AddComponent<TextMeshProUGUI>();
            if (font != null)
            {
                tmp.font = font;
                if (font.material != null) tmp.fontSharedMaterial = font.material;
            }
            tmp.text = labelText;
            tmp.fontSize = 15f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.color = new Color(0.231f, 0.188f, 0.149f, 1f);
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.raycastTarget = false;

            labelComponent = tmp;
            return btn;
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                {
                    if (!scenes[i].enabled)
                    {
                        scenes[i].enabled = true;
                        EditorBuildSettings.scenes = scenes.ToArray();
                    }
                    return;
                }
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
