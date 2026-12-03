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
        // Sample.gif: 18 frames x 50ms per hop cycle.
        private const float LoopDuration = 0.90f;
        private static readonly Vector3 InitialCharacterPosition = new Vector3(0f, -4.25f, 0f);
        private static readonly Vector3 InitialCharacterScale = new Vector3(0.36f, 0.36f, 1f);

        // ------------------------------------------------------------------
        // Shared rig (texture pixel space, y-up). Every part PNG and the single
        // image share the same 2480x3508 canvas, so one skeleton drives both.
        // ------------------------------------------------------------------
        private const int MaskDownsample = 4;
        private static readonly Vector2 RigPivotPx = new Vector2(1326f, 266f); // ground under the character

        private const int BoneRoot = 0;
        private const int BoneBody = 1;
        private const int BoneHead = 2;
        private const int BoneArmFront = 3;
        private const int BoneArmBack = 4;
        private const int BoneLegFront = 5;
        private const int BoneLegBack = 6;
        private const int BonePackage = 7;
        private const int BoneCount = 8;

        private struct RigBoneSpec
        {
            public string Name;
            public int Parent;
            public Vector2 HeadPx;
            public Vector2 TailPx;
        }

        private static readonly RigBoneSpec[] RigBones =
        {
            new RigBoneSpec { Name = "Bone_Root",      Parent = -1,        HeadPx = new Vector2(1326f, 266f),  TailPx = new Vector2(1326f, 520f) },
            new RigBoneSpec { Name = "Bone_Body",      Parent = BoneRoot,  HeadPx = new Vector2(1330f, 700f),  TailPx = new Vector2(1308f, 1000f) },
            new RigBoneSpec { Name = "Bone_Head",      Parent = BoneBody,  HeadPx = new Vector2(1305f, 1000f), TailPx = new Vector2(1235f, 1560f) },
            new RigBoneSpec { Name = "Bone_Arm_Front", Parent = BoneBody,  HeadPx = new Vector2(1420f, 965f),  TailPx = new Vector2(1560f, 1420f) },
            new RigBoneSpec { Name = "Bone_Arm_Back",  Parent = BoneBody,  HeadPx = new Vector2(1190f, 905f),  TailPx = new Vector2(770f, 1300f) },
            new RigBoneSpec { Name = "Bone_Leg_Front", Parent = BoneRoot,  HeadPx = new Vector2(1390f, 716f),  TailPx = new Vector2(1150f, 300f) },
            new RigBoneSpec { Name = "Bone_Leg_Back",  Parent = BoneRoot,  HeadPx = new Vector2(1420f, 711f),  TailPx = new Vector2(1720f, 560f) },
            // Box is parented to Root (not Body) so it never inherits the body stretch.
            new RigBoneSpec { Name = "Bone_Package",   Parent = BoneRoot,  HeadPx = new Vector2(1161f, 1368f), TailPx = new Vector2(1661f, 1368f) }
        };

        private enum PartWeightKind
        {
            Body,
            Head,
            Ear,
            Package,
            ArmFront,
            ArmBack,
            LegFront,
            LegBack
        }

        private struct PartSpec
        {
            public string Name;
            public int SortingOrder;
            public PartWeightKind WeightKind;
            public float CellSizePx;
        }

        private sealed class PartMask
        {
            public PartSpec Spec;
            public int TexW;
            public int TexH;
            public int MaskW;
            public int MaskH;
            public byte[] Alpha; // downsampled max-alpha
            public RectInt BoundsPx; // trimmed alpha bounds in texture pixels
            public Sprite Sprite;

            public byte SampleAlpha(float px, float py)
            {
                int mx = Mathf.FloorToInt(px / MaskDownsample);
                int my = Mathf.FloorToInt(py / MaskDownsample);
                if (mx < 0 || my < 0 || mx >= MaskW || my >= MaskH) return 0;
                return Alpha[my * MaskW + mx];
            }
        }

        private static readonly PartSpec[] PartSpecs =
        {
            new PartSpec { Name = "Body",     SortingOrder = 4, WeightKind = PartWeightKind.Body,     CellSizePx = 28f },
            new PartSpec { Name = "Head",     SortingOrder = 5, WeightKind = PartWeightKind.Head,     CellSizePx = 32f },
            new PartSpec { Name = "Ear",      SortingOrder = 2, WeightKind = PartWeightKind.Ear,      CellSizePx = 64f },
            new PartSpec { Name = "leftArm",  SortingOrder = 6, WeightKind = PartWeightKind.ArmFront, CellSizePx = 24f },
            new PartSpec { Name = "rightArm", SortingOrder = 3, WeightKind = PartWeightKind.ArmBack,  CellSizePx = 24f },
            new PartSpec { Name = "leftLeg",  SortingOrder = 2, WeightKind = PartWeightKind.LegFront, CellSizePx = 24f },
            new PartSpec { Name = "rightLeg", SortingOrder = 1, WeightKind = PartWeightKind.LegBack,  CellSizePx = 24f },
            new PartSpec { Name = "Package",  SortingOrder = 7, WeightKind = PartWeightKind.Package,  CellSizePx = 96f }
        };

        [MenuItem("Tools/UI Showcase/Setup TitleLogoScene")]
        public static void SetupTitleLogoScene()
        {
            EnsureFolders();

            // 1. Configure Background Textures
            ConfigureBackgroundImporter(BgHorizontalPath);
            ConfigureBackgroundImporter(BgVerticalPath);

            // 2. Load part alpha masks (all parts share one canvas) and rig every part sprite
            //    against the same skeleton so joints deform as one continuous surface.
            var parts = new List<PartMask>(PartSpecs.Length);
            for (int i = 0; i < PartSpecs.Length; i++)
            {
                PartSpec spec = PartSpecs[i];
                string assetPath = $"{CharactorRoot}/{spec.Name}.png";
                PartMask mask = LoadPartMask(assetPath, spec);
                if (mask == null)
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to read part mask at {assetPath}");
                    return;
                }
                parts.Add(mask);
            }

            for (int i = 0; i < parts.Count; i++)
            {
                string assetPath = $"{CharactorRoot}/{parts[i].Spec.Name}.png";
                parts[i].Sprite = RigPartSprite(assetPath, parts[i]);
                if (parts[i].Sprite == null)
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to rig sprite at {assetPath}");
                    return;
                }
            }

            ConfigureSpriteAtlas();

            // 3. Build Scene & Prefab
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Camera cam = CreateCamera();
            Sprite bgHorizSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgHorizontalPath);
            Sprite bgVertSprite = AssetDatabase.LoadAssetAtPath<Sprite>(BgVerticalPath);

            SpriteRenderer bgHorizRenderer = CreateBackgroundObject("TitleBGHorizontal", bgHorizSprite);
            SpriteRenderer bgVertRenderer = CreateBackgroundObject("TitleBGVertical", bgVertSprite);

            GameObject skeletonRoot = BuildSegmentedSkeleton(parts, out Dictionary<string, Transform> boneMap);

            // 4. Create AnimationClip & AnimatorController
            AnimationClip clip = CreateHopStretchClip(ClipPath, "TitleCharacter_StretchLoop", boneMap);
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

            PrefabUtility.SaveAsPrefabAssetAndConnect(
                skeletonRoot,
                PrefabPath,
                InteractionMode.AutomatedAction
            );
            skeletonRoot.transform.position = InitialCharacterPosition;
            skeletonRoot.transform.localScale = InitialCharacterScale;

            // 4b. Single image: same skeleton, weights derived from the part masks
            Sprite singleSprite = RigSingleCharacterSprite(SingleCharPath, parts);
            if (singleSprite == null)
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Failed to configure single character sprite at {SingleCharPath}");
                return;
            }

            GameObject singleRoot = BuildSingleSkeletonHierarchy(singleSprite, out Dictionary<string, Transform> singleBoneMap);
            AnimationClip singleClip = CreateHopStretchClip(SingleClipPath, "TitleCharacterSingle_StretchLoop", singleBoneMap);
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

        // ------------------------------------------------------------------
        // Mask loading
        // ------------------------------------------------------------------

        private static PartMask LoadPartMask(string assetPath, PartSpec spec)
        {
            if (!File.Exists(assetPath))
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Missing file: {assetPath}");
                return null;
            }

            var tempTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!tempTex.LoadImage(File.ReadAllBytes(assetPath)))
                {
                    Debug.LogError($"[TitleLogoSceneBuilder] Failed to decode PNG: {assetPath}");
                    return null;
                }

                int w = tempTex.width;
                int h = tempTex.height;
                Color32[] pixels = tempTex.GetPixels32();

                int mw = (w + MaskDownsample - 1) / MaskDownsample;
                int mh = (h + MaskDownsample - 1) / MaskDownsample;
                var alpha = new byte[mw * mh];
                for (int y = 0; y < h; y++)
                {
                    int row = y * w;
                    int mrow = (y / MaskDownsample) * mw;
                    for (int x = 0; x < w; x++)
                    {
                        byte a = pixels[row + x].a;
                        int idx = mrow + x / MaskDownsample;
                        if (a > alpha[idx]) alpha[idx] = a;
                    }
                }

                // Trimmed bounds that ignore stray specks (rows/cols need several solid cells).
                var rowCount = new int[mh];
                var colCount = new int[mw];
                for (int my = 0; my < mh; my++)
                {
                    for (int mx = 0; mx < mw; mx++)
                    {
                        if (alpha[my * mw + mx] > 128)
                        {
                            rowCount[my]++;
                            colCount[mx]++;
                        }
                    }
                }

                const int minCells = 4;
                int minCx = mw, maxCx = -1, minCy = mh, maxCy = -1;
                for (int my = 0; my < mh; my++)
                {
                    if (rowCount[my] < minCells) continue;
                    for (int mx = 0; mx < mw; mx++)
                    {
                        if (colCount[mx] < minCells || alpha[my * mw + mx] <= 128) continue;
                        if (mx < minCx) minCx = mx;
                        if (mx > maxCx) maxCx = mx;
                        if (my < minCy) minCy = my;
                        if (my > maxCy) maxCy = my;
                    }
                }

                RectInt bounds = maxCx < minCx
                    ? new RectInt(0, 0, w, h)
                    : new RectInt(
                        minCx * MaskDownsample,
                        minCy * MaskDownsample,
                        Mathf.Min(w, (maxCx + 1) * MaskDownsample) - minCx * MaskDownsample,
                        Mathf.Min(h, (maxCy + 1) * MaskDownsample) - minCy * MaskDownsample);

                return new PartMask
                {
                    Spec = spec,
                    TexW = w,
                    TexH = h,
                    MaskW = mw,
                    MaskH = mh,
                    Alpha = alpha,
                    BoundsPx = bounds
                };
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tempTex);
            }
        }

        // ------------------------------------------------------------------
        // Rigging (bones + grid mesh + weights) through the Sprite Editor data providers
        // ------------------------------------------------------------------

        private static Sprite RigPartSprite(string assetPath, PartMask part)
        {
            BuildGrid(part.BoundsPx, part.TexW, part.TexH, part.Spec.CellSizePx,
                out Vector2[] positions, out int[] indices, out Vector2Int[] edges);

            var weights = new float[positions.Length][];
            for (int i = 0; i < positions.Length; i++)
            {
                weights[i] = ComputePartWeights(part.Spec.WeightKind, positions[i]);
            }

            return ApplySpriteRig(assetPath, part.TexW, part.TexH, positions, weights, indices, edges);
        }

        private static Sprite RigSingleCharacterSprite(string assetPath, List<PartMask> parts)
        {
            PartMask single = LoadPartMask(assetPath, default);
            if (single == null) return null;

            const float cell = 24f;
            BuildGrid(single.BoundsPx, single.TexW, single.TexH, cell,
                out Vector2[] positions, out int[] indices, out Vector2Int[] edges);

            int vertCountX = Mathf.CeilToInt((single.BoundsPx.width + 2f * GridPadPx) / cell) + 1;
            int vertCount = positions.Length;

            // Label each vertex with the top-most visible part (same layering as the segmented prefab).
            var sortedParts = new List<PartMask>(parts);
            sortedParts.Sort((a, b) => b.Spec.SortingOrder.CompareTo(a.Spec.SortingOrder));

            var label = new int[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                label[i] = -1;
                for (int p = 0; p < sortedParts.Count; p++)
                {
                    if (sortedParts[p].SampleAlpha(positions[i].x, positions[i].y) > 40)
                    {
                        label[i] = (int)sortedParts[p].Spec.WeightKind;
                        break;
                    }
                }
            }

            // Fill unlabeled (transparent) vertices from the nearest labeled neighbour (grid BFS).
            var queue = new Queue<int>();
            for (int i = 0; i < vertCount; i++)
            {
                if (label[i] >= 0) queue.Enqueue(i);
            }
            while (queue.Count > 0)
            {
                int i = queue.Dequeue();
                int cx = i % vertCountX;
                int[] neighbours = { cx > 0 ? i - 1 : -1, cx < vertCountX - 1 ? i + 1 : -1, i - vertCountX, i + vertCountX };
                foreach (int n in neighbours)
                {
                    if (n < 0 || n >= vertCount || label[n] >= 0) continue;
                    label[n] = label[i];
                    queue.Enqueue(n);
                }
            }

            var weights = new float[vertCount][];
            var pinned = new bool[vertCount];
            for (int i = 0; i < vertCount; i++)
            {
                var kind = (PartWeightKind)Mathf.Max(0, label[i]);
                weights[i] = ComputePartWeights(kind, positions[i]);
                // Keep the box rigid: its vertices never get blended.
                pinned[i] = kind == PartWeightKind.Package;
            }

            // Soften label boundaries (e.g. face under the box edge) so the single mesh bends smoothly.
            for (int iter = 0; iter < 3; iter++)
            {
                var next = new float[vertCount][];
                for (int i = 0; i < vertCount; i++)
                {
                    if (pinned[i])
                    {
                        next[i] = weights[i];
                        continue;
                    }

                    int cx = i % vertCountX;
                    var acc = new float[BoneCount];
                    float total = 0f;
                    AccumulateWeights(acc, weights[i], 2f, ref total);
                    if (cx > 0) AccumulateWeights(acc, weights[i - 1], 1f, ref total);
                    if (cx < vertCountX - 1) AccumulateWeights(acc, weights[i + 1], 1f, ref total);
                    if (i - vertCountX >= 0) AccumulateWeights(acc, weights[i - vertCountX], 1f, ref total);
                    if (i + vertCountX < vertCount) AccumulateWeights(acc, weights[i + vertCountX], 1f, ref total);
                    for (int b = 0; b < BoneCount; b++) acc[b] /= total;
                    next[i] = acc;
                }
                weights = next;
            }

            return ApplySpriteRig(assetPath, single.TexW, single.TexH, positions, weights, indices, edges);
        }

        private static void AccumulateWeights(float[] acc, float[] src, float factor, ref float total)
        {
            for (int b = 0; b < BoneCount; b++) acc[b] += src[b] * factor;
            total += factor;
        }

        private const float GridPadPx = 6f;

        private static void BuildGrid(
            RectInt bounds, int texW, int texH, float cell,
            out Vector2[] positions, out int[] indices, out Vector2Int[] edges)
        {
            float minX = Mathf.Max(0f, bounds.xMin - GridPadPx);
            float minY = Mathf.Max(0f, bounds.yMin - GridPadPx);
            float maxX = Mathf.Min(texW, bounds.xMax + GridPadPx);
            float maxY = Mathf.Min(texH, bounds.yMax + GridPadPx);

            int cols = Mathf.Max(1, Mathf.CeilToInt((bounds.width + 2f * GridPadPx) / cell));
            int rows = Mathf.Max(1, Mathf.CeilToInt((bounds.height + 2f * GridPadPx) / cell));
            int vx = cols + 1;
            int vy = rows + 1;

            positions = new Vector2[vx * vy];
            for (int r = 0; r < vy; r++)
            {
                float py = Mathf.Lerp(minY, maxY, (float)r / rows);
                for (int c = 0; c < vx; c++)
                {
                    positions[r * vx + c] = new Vector2(Mathf.Lerp(minX, maxX, (float)c / cols), py);
                }
            }

            indices = new int[cols * rows * 6];
            int cursor = 0;
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    int v00 = r * vx + c;
                    int v10 = v00 + 1;
                    int v01 = v00 + vx;
                    int v11 = v01 + 1;
                    indices[cursor++] = v00;
                    indices[cursor++] = v11;
                    indices[cursor++] = v10;
                    indices[cursor++] = v00;
                    indices[cursor++] = v01;
                    indices[cursor++] = v11;
                }
            }

            var edgeList = new List<Vector2Int>(cols * 2 + rows * 2);
            int topRow = rows * vx;
            for (int c = 0; c < cols; c++)
            {
                edgeList.Add(new Vector2Int(c, c + 1));
                edgeList.Add(new Vector2Int(topRow + c + 1, topRow + c));
            }
            for (int r = 0; r < rows; r++)
            {
                edgeList.Add(new Vector2Int(r * vx + cols, (r + 1) * vx + cols));
                edgeList.Add(new Vector2Int((r + 1) * vx, r * vx));
            }
            edges = edgeList.ToArray();
        }

        /// <summary>
        /// Per-part skin weights. Joints blend into the parent bone so the line where two
        /// parts meet is moved by the same bone on both sides (no visible tearing).
        /// </summary>
        private static float[] ComputePartWeights(PartWeightKind kind, Vector2 p)
        {
            var w = new float[BoneCount];
            switch (kind)
            {
                case PartWeightKind.Body:
                    w[BoneBody] = 1f;
                    break;

                case PartWeightKind.Head:
                {
                    float d = Vector2.Distance(p, RigBones[BoneHead].HeadPx);
                    float t = SmoothStep01(70f, 240f, d);
                    w[BoneBody] = 1f - t;
                    w[BoneHead] = t;
                    break;
                }

                case PartWeightKind.Ear:
                    w[BoneHead] = 1f;
                    break;

                case PartWeightKind.Package:
                    w[BonePackage] = 1f;
                    break;

                case PartWeightKind.ArmFront:
                case PartWeightKind.ArmBack:
                {
                    int bone = kind == PartWeightKind.ArmFront ? BoneArmFront : BoneArmBack;
                    float t = ProjectOnBone(bone, p);
                    float wBody = 1f - SmoothStep01(0.00f, 0.32f, t); // shoulder follows the torso
                    float wPkg = SmoothStep01(0.70f, 1.00f, t);        // fist follows the box
                    w[BoneBody] = wBody;
                    w[BonePackage] = wPkg;
                    w[bone] = Mathf.Max(0f, 1f - wBody - wPkg);
                    break;
                }

                case PartWeightKind.LegFront:
                case PartWeightKind.LegBack:
                {
                    int bone = kind == PartWeightKind.LegFront ? BoneLegFront : BoneLegBack;
                    float t = ProjectOnBone(bone, p);
                    float wBody = 1f - SmoothStep01(0.08f, 0.36f, t); // hip stays under the jacket hem
                    w[BoneBody] = wBody;
                    w[bone] = 1f - wBody;
                    break;
                }
            }
            return w;
        }

        private static float ProjectOnBone(int bone, Vector2 p)
        {
            Vector2 a = RigBones[bone].HeadPx;
            Vector2 ab = RigBones[bone].TailPx - a;
            return Vector2.Dot(p - a, ab) / ab.sqrMagnitude;
        }

        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static List<SpriteBone> BuildRigSpriteBones()
        {
            var bones = new List<SpriteBone>(RigBones.Length);
            var worldAngles = new float[RigBones.Length];
            var colors = new[]
            {
                new Color32(255, 190, 90, 255), new Color32(100, 180, 255, 255), new Color32(255, 130, 180, 255),
                new Color32(200, 120, 255, 255), new Color32(90, 220, 220, 255), new Color32(255, 140, 60, 255),
                new Color32(150, 90, 255, 255), new Color32(240, 210, 90, 255)
            };

            for (int i = 0; i < RigBones.Length; i++)
            {
                RigBoneSpec spec = RigBones[i];
                Vector2 dir = spec.TailPx - spec.HeadPx;
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
                worldAngles[i] = angle;

                Vector3 position;
                float localAngle;
                if (spec.Parent < 0)
                {
                    position = spec.HeadPx; // sprite-rect pixel space (rect == full canvas)
                    localAngle = angle;
                }
                else
                {
                    Vector2 delta = spec.HeadPx - RigBones[spec.Parent].HeadPx;
                    position = Quaternion.Euler(0f, 0f, -worldAngles[spec.Parent]) * delta;
                    localAngle = angle - worldAngles[spec.Parent];
                }

                bones.Add(new SpriteBone
                {
                    name = spec.Name,
                    guid = GUID.Generate().ToString(),
                    position = position,
                    rotation = Quaternion.Euler(0f, 0f, localAngle),
                    length = dir.magnitude,
                    parentId = spec.Parent,
                    color = colors[i % colors.Length]
                });
            }
            return bones;
        }

        private static Sprite ApplySpriteRig(
            string assetPath, int texW, int texH,
            Vector2[] positions, float[][] weights, int[] indices, Vector2Int[] edges)
        {
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return null;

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
            // Shared pivot: every part lines up at the same origin, so one bone set fits all skins.
            settings.spritePivot = new Vector2(RigPivotPx.x / texW, RigPivotPx.y / texH);
            settings.spritePixelsPerUnit = PixelsPerUnit;
            settings.spriteGenerateFallbackPhysicsShape = false;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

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
            if (boneProvider == null || meshProvider == null)
            {
                Debug.LogError($"[TitleLogoSceneBuilder] Skinning data providers unavailable for {assetPath}");
                return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            }

            boneProvider.SetBones(spriteGuid, BuildRigSpriteBones());

            var vertices = new Vertex2DMetaData[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                vertices[i] = new Vertex2DMetaData
                {
                    position = positions[i],
                    boneWeight = ToBoneWeight(weights[i])
                };
            }

            meshProvider.SetVertices(spriteGuid, vertices);
            meshProvider.SetIndices(spriteGuid, indices);
            meshProvider.SetEdges(spriteGuid, edges);

            dataProvider.Apply();
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
        }

        private static BoneWeight ToBoneWeight(float[] w)
        {
            var order = new int[BoneCount];
            for (int i = 0; i < BoneCount; i++) order[i] = i;
            Array.Sort(order, (a, b) => w[b].CompareTo(w[a]));

            float sum = 0f;
            for (int k = 0; k < 4; k++) sum += Mathf.Max(0f, w[order[k]]);
            if (sum <= 1e-5f)
            {
                return new BoneWeight { boneIndex0 = BoneBody, weight0 = 1f };
            }

            float Norm(int k) => Mathf.Max(0f, w[order[k]]) / sum;
            return new BoneWeight
            {
                boneIndex0 = order[0], weight0 = Norm(0),
                boneIndex1 = order[1], weight1 = Norm(1),
                boneIndex2 = order[2], weight2 = Norm(2),
                boneIndex3 = order[3], weight3 = Norm(3)
            };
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

        // ------------------------------------------------------------------
        // Hierarchies
        // ------------------------------------------------------------------

        private static GameObject BuildSegmentedSkeleton(
            List<PartMask> parts,
            out Dictionary<string, Transform> boneMap)
        {
            boneMap = new Dictionary<string, Transform>(StringComparer.Ordinal);

            var root = new GameObject("TitleCharacterSkeleton");
            root.AddComponent<Animator>();
            var sg = root.AddComponent<SortingGroup>();
            sg.sortingOrder = 10;
            root.AddComponent<TitleSkeletonController>();

            // One shared bone set; every part is skinned to it (like a PSD Importer character).
            Transform[] bones = CreateBoneTransforms(root.transform, parts[0].Sprite.GetBones(), boneMap);

            for (int i = 0; i < parts.Count; i++)
            {
                var partGo = new GameObject(parts[i].Spec.Name);
                partGo.transform.SetParent(root.transform, false);
                partGo.transform.localPosition = Vector3.zero;
                partGo.transform.localRotation = Quaternion.identity;
                partGo.transform.localScale = Vector3.one;

                var sr = partGo.AddComponent<SpriteRenderer>();
                sr.sprite = parts[i].Sprite;
                sr.sortingOrder = parts[i].Spec.SortingOrder;

                BindSpriteSkin(partGo.AddComponent<SpriteSkin>(), bones);
            }

            return root;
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

            Transform[] bones = CreateBoneTransforms(root.transform, singleSprite.GetBones(), boneMap);
            BindSpriteSkin(root.AddComponent<SpriteSkin>(), bones);
            return root;
        }

        private static Transform[] CreateBoneTransforms(Transform root, SpriteBone[] spriteBones, Dictionary<string, Transform> boneMap)
        {
            if (spriteBones == null || spriteBones.Length == 0)
            {
                Debug.LogError("[TitleLogoSceneBuilder] Sprite has no bones; skinning skipped.");
                return Array.Empty<Transform>();
            }

            var transforms = new Transform[spriteBones.Length];
            for (int i = 0; i < spriteBones.Length; i++)
            {
                SpriteBone sb = spriteBones[i];
                Transform parent = sb.parentId >= 0 && sb.parentId < i ? transforms[sb.parentId] : root;

                var boneGo = new GameObject(sb.name);
                boneGo.transform.SetParent(parent, false);
                boneGo.transform.localPosition = sb.position;
                boneGo.transform.localRotation = sb.rotation;
                boneGo.transform.localScale = Vector3.one;

                transforms[i] = boneGo.transform;
                boneMap[sb.name] = boneGo.transform;
            }
            return transforms;
        }

        private static void BindSpriteSkin(SpriteSkin skin, Transform[] bones)
        {
            if (bones.Length == 0) return;
            skin.autoRebind = false;
            skin.SetRootBone(bones[0]);
            skin.SetBoneTransforms(bones);
        }

        // ------------------------------------------------------------------
        // Animation (shared by segmented + single, both use the same bone names)
        // ------------------------------------------------------------------

        private static AnimationClip CreateHopStretchClip(string clipPath, string clipName, Dictionary<string, Transform> boneMap)
        {
            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            bool isNew = clip == null;
            if (isNew)
            {
                clip = new AnimationClip();
            }
            else
            {
                clip.ClearCurves();
            }
            clip.name = clipName;
            clip.frameRate = 60f;
            clip.wrapMode = WrapMode.Loop;

            // Phase layout from Sample.gif: rise (0 -> 0.28), settle (0.5), dip (0.75), back to 0.
            float[] beat = { 0f, 0.28f, 0.50f, 0.75f, 1f };
            float[] lag = { 0f, 0.33f, 0.56f, 0.80f, 1f };

            // 1. Body (torso + everything parented to it): bob up/down with gentle vertical stretch.
            //    Bone_Body points up, so local X = along the body (vertical stretch), local Y = width.
            string body = "Bone_Root/Bone_Body";
            AddLift(clip, boneMap, body, beat, new[] { 0f, 0.38f, 0.04f, -0.24f, 0f });
            AddScale(clip, boneMap, body, "x", beat, new[] { 1f, 1.035f, 1f, 0.972f, 1f });
            AddScale(clip, boneMap, body, "y", beat, new[] { 1f, 0.988f, 1f, 1.012f, 1f });
            AddRotation(clip, boneMap, body, beat, new[] { 0f, -0.6f, 0f, 0.5f, 0f });

            // 2. Head: follow-through nod, partial counter-scale so the face stretches only a little.
            string head = "Bone_Root/Bone_Body/Bone_Head";
            AddRotation(clip, boneMap, head, new[] { 0f, 0.34f, 0.58f, 0.82f, 1f }, new[] { 0.3f, -1.1f, 0f, 0.9f, 0.3f });
            AddScale(clip, boneMap, head, "x", beat, new[] { 1f, 0.985f, 1f, 1.012f, 1f });

            // 3. Arms: slight lagging swing; shoulders/fists are skinned to Body/Package so they stay attached.
            AddRotation(clip, boneMap, "Bone_Root/Bone_Body/Bone_Arm_Front", new[] { 0f, 0.32f, 0.56f, 0.80f, 1f }, new[] { 0f, 1.2f, 0f, -0.9f, 0f });
            AddRotation(clip, boneMap, "Bone_Root/Bone_Body/Bone_Arm_Back", new[] { 0f, 0.32f, 0.56f, 0.80f, 1f }, new[] { 0f, -1.2f, 0f, 0.9f, 0f });

            // 4. Package: rides higher with a small delay, slight tilt, almost no deformation (~0.5%).
            string pkg = "Bone_Root/Bone_Package";
            AddLift(clip, boneMap, pkg, lag, new[] { 0.02f, 0.72f, 0.24f, -0.18f, 0.02f });
            AddRotation(clip, boneMap, pkg, new[] { 0f, 0.33f, 0.58f, 0.82f, 1f }, new[] { 0.2f, -1.4f, 0f, 0.8f, 0.2f });
            AddScale(clip, boneMap, pkg, "x", lag, new[] { 1f, 0.996f, 1f, 1.004f, 1f });
            AddScale(clip, boneMap, pkg, "y", lag, new[] { 1f, 1.006f, 1f, 0.995f, 1f });

            // 5. Legs: open the stride like a running hop, lift a little, stretch along the leg, then return.
            //    Front leg spreads clockwise (foot forward/up), back leg counter-clockwise (foot back/up).
            string legFront = "Bone_Root/Bone_Leg_Front";
            string legBack = "Bone_Root/Bone_Leg_Back";
            float[] legLift = { 0f, 0.14f, 0.03f, -0.04f, 0f };
            float[] legStretch = { 1f, 1.035f, 1f, 0.985f, 1f };
            AddLift(clip, boneMap, legFront, beat, legLift);
            AddLift(clip, boneMap, legBack, beat, legLift);
            AddRotation(clip, boneMap, legFront, beat, new[] { 0f, -5.0f, -0.6f, 1.4f, 0f });
            AddRotation(clip, boneMap, legBack, beat, new[] { 0f, 6.0f, 0.6f, -1.6f, 0f });
            AddScale(clip, boneMap, legFront, "x", beat, legStretch);
            AddScale(clip, boneMap, legBack, "x", beat, legStretch);

            AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
            settings.loopTime = true;
            AnimationUtility.SetAnimationClipSettings(clip, settings);

            if (isNew)
            {
                AssetDatabase.CreateAsset(clip, clipPath);
            }
            else
            {
                EditorUtility.SetDirty(clip);
            }
            return clip;
        }

        private static Transform FindBone(Dictionary<string, Transform> boneMap, string path)
        {
            string name = path.Substring(path.LastIndexOf('/') + 1);
            boneMap.TryGetValue(name, out Transform bone);
            if (bone == null) Debug.LogError($"[TitleLogoSceneBuilder] Bone not found: {path}");
            return bone;
        }

        /// <summary>Translate the bone along world-up (expressed in its parent's local space).</summary>
        private static void AddLift(AnimationClip clip, Dictionary<string, Transform> boneMap, string path, float[] phases, float[] liftUnits)
        {
            Transform bone = FindBone(boneMap, path);
            if (bone == null) return;
            Vector3 rest = bone.localPosition;
            Vector3 upLocal = bone.parent != null ? bone.parent.InverseTransformDirection(Vector3.up) : Vector3.up;

            var xs = new float[liftUnits.Length];
            var ys = new float[liftUnits.Length];
            for (int i = 0; i < liftUnits.Length; i++)
            {
                xs[i] = rest.x + upLocal.x * liftUnits[i];
                ys[i] = rest.y + upLocal.y * liftUnits[i];
            }
            SetPeriodicCurve(clip, path, "m_LocalPosition.x", phases, xs);
            SetPeriodicCurve(clip, path, "m_LocalPosition.y", phases, ys);
        }

        private static void AddRotation(AnimationClip clip, Dictionary<string, Transform> boneMap, string path, float[] phases, float[] offsetDeg)
        {
            Transform bone = FindBone(boneMap, path);
            if (bone == null) return;
            float rest = bone.localEulerAngles.z;
            var values = new float[offsetDeg.Length];
            for (int i = 0; i < values.Length; i++) values[i] = rest + offsetDeg[i];
            SetPeriodicCurve(clip, path, "localEulerAnglesRaw.z", phases, values);
        }

        private static void AddScale(AnimationClip clip, Dictionary<string, Transform> boneMap, string path, string axis, float[] phases, float[] values)
        {
            if (FindBone(boneMap, path) == null) return;
            SetPeriodicCurve(clip, path, "m_LocalScale." + axis, phases, values);
        }

        /// <summary>
        /// Loop-safe curve: phases are normalized (first 0, last 1, equal end values). Extremum keys get flat
        /// tangents, the rest use wrap-around Catmull-Rom tangents so the loop seam has no hitch.
        /// </summary>
        private static void SetPeriodicCurve(AnimationClip clip, string relativePath, string propertyName, float[] phases, float[] values)
        {
            int n = phases.Length;
            int period = n - 1; // last key duplicates the first
            var keyframes = new Keyframe[n];
            for (int i = 0; i < n; i++)
            {
                int k = i % period;
                int prev = (k - 1 + period) % period;
                int next = (k + 1) % period;

                float tPrev = phases[prev] - (prev >= k ? 1f : 0f);
                float tNext = phases[next] + (next <= k ? 1f : 0f);
                float v = values[k];
                float vPrev = values[prev];
                float vNext = values[next];

                bool isExtremum = (v >= vPrev && v >= vNext) || (v <= vPrev && v <= vNext);
                float tangent = isExtremum ? 0f : (vNext - vPrev) / ((tNext - tPrev) * LoopDuration);

                keyframes[i] = new Keyframe(phases[i] * LoopDuration, values[i], tangent, tangent);
            }

            var curve = new AnimationCurve(keyframes);
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Free);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Free);
            }

            var binding = EditorCurveBinding.FloatCurve(relativePath, typeof(Transform), propertyName);
            AnimationUtility.SetEditorCurve(clip, binding, curve);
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
