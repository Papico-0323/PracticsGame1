using System;
using System.Collections.Generic;
using UnityEngine;

namespace SnowballTimeAttack
{
    public enum CourseDifficulty
    {
        Easy = 0,
        Normal = 1,
        Hard = 2
    }

    [Serializable]
    public struct DifficultyPreset
    {
        public CourseDifficulty difficulty;
        public string displayName;
        public float slopeAngleDeg;
        public float slopeLength;
        public float goalDistance;
        public int minObstaclesPerSegment;
        public int maxObstaclesPerSegment;
        public float corridorWidth;
        public float parTimeSeconds;
        public int rankSThreshold;
        public int rankAThreshold;
        public int rankBThreshold;
        public Vector3 cameraExtraOffset;
    }

    /// <summary>
    /// Deterministically generates course geometry (length, slope angle, zone visuals, goal)
    /// and passable random obstacle layouts (trees & rocks) from a difficulty preset and integer seed.
    /// </summary>
    public class CourseGenerator : MonoBehaviour
    {
        private struct PlacedObstacle
        {
            public float S;
            public float X;
            public float Radius;
        }

        [Header("Scene References")]
        [SerializeField] private Transform courseRoot;
        [SerializeField] private Transform snowSlope;
        [SerializeField] private Transform obstaclesRoot;
        [SerializeField] private Transform itemsRoot;
        [SerializeField] private Transform goalRoot;
        [SerializeField] private SnowballController snowball;
        [SerializeField] private SnowballCameraFollow cameraFollow;
        [SerializeField] private MocoAutopilot autopilot;

        [Header("Visual Assets (Reused Primitives & Materials)")]
        [SerializeField] private Mesh coneMesh;
        [SerializeField] private Material treeTrunkMaterial;
        [SerializeField] private Material treeFoliageMaterial;
        [SerializeField] private Material rockMaterial;
        [SerializeField] private Material snowPileMaterial;
        [SerializeField] private Material shieldMaterial;
        [SerializeField] private Material boostPadMaterial;

        [Header("Seed Settings")]
        [SerializeField] private bool useFixedSeed;
        [SerializeField] private int fixedSeed = 123456;

        [Header("Course Layout")]
        [SerializeField] private float courseWidth = 24f;
        [SerializeField] private float slopeThickness = 1f;
        [SerializeField] private float wallHeight = 3.5f;
        [SerializeField] private float wallThickness = 1.2f;
        [SerializeField] private float startDistance = 6f;
        [SerializeField] private float startSafeDistance = 18f;
        [SerializeField] private float goalSafeDistance = 14f;

        [Header("Obstacle Generation")]
        [SerializeField] private float segmentLength = 10f;
        [SerializeField] private float maxCorridorShiftPerSegment = 4.5f;
        [SerializeField] private float minObstacleSpacing = 1.4f;
        [SerializeField] private float treeProbability = 0.55f;
        [SerializeField] private float wallObstacleMargin = 2.0f;
        [SerializeField] private int maxPlacementAttemptsPerObstacle = 24;

        [Header("Item Generation")]
        [SerializeField] private int snowPileCount = 6;
        [SerializeField] private int shieldCount = 3;
        [SerializeField] private int boostPadCount = 4;
        [SerializeField] private float snowPileGrowthAmount = 0.25f;
        [SerializeField] private float boostSpeedImpulse = 9.0f;
        [SerializeField] private float boostMaxSpeedBonus = 6.0f;
        [SerializeField] private float boostDuration = 1.2f;
        [SerializeField] private float minItemObstacleClearance = 1.6f;
        [SerializeField] private float minItemSpacing = 6.0f;
        [SerializeField] private int maxPlacementAttemptsPerItem = 32;

        [Header("Difficulty Presets")]
        [SerializeField] private DifficultyPreset easyPreset = new DifficultyPreset
        {
            difficulty = CourseDifficulty.Easy,
            displayName = "EASY",
            slopeAngleDeg = 11f,
            slopeLength = 150f,
            goalDistance = 132f,
            minObstaclesPerSegment = 1,
            maxObstaclesPerSegment = 2,
            corridorWidth = 6.5f,
            parTimeSeconds = 22f,
            rankSThreshold = 3950,
            rankAThreshold = 3300,
            rankBThreshold = 2500,
            cameraExtraOffset = new Vector3(0f, -0.3f, 0.4f)
        };

        [SerializeField] private DifficultyPreset normalPreset = new DifficultyPreset
        {
            difficulty = CourseDifficulty.Normal,
            displayName = "NORMAL",
            slopeAngleDeg = 14f,
            slopeLength = 190f,
            goalDistance = 172f,
            minObstaclesPerSegment = 2,
            maxObstaclesPerSegment = 3,
            corridorWidth = 5.6f,
            parTimeSeconds = 25f,
            rankSThreshold = 4100,
            rankAThreshold = 3400,
            rankBThreshold = 2600,
            cameraExtraOffset = Vector3.zero
        };

        [SerializeField] private DifficultyPreset hardPreset = new DifficultyPreset
        {
            difficulty = CourseDifficulty.Hard,
            displayName = "HARD",
            slopeAngleDeg = 17f,
            slopeLength = 240f,
            goalDistance = 222f,
            minObstaclesPerSegment = 3,
            maxObstaclesPerSegment = 4,
            corridorWidth = 5.0f,
            parTimeSeconds = 30f,
            rankSThreshold = 4250,
            rankAThreshold = 3550,
            rankBThreshold = 2800,
            cameraExtraOffset = new Vector3(0f, 0.6f, -0.6f)
        };

        public bool UseFixedSeed => useFixedSeed;
        public int FixedSeed => fixedSeed;
        public int LastUsedSeed { get; private set; }
        public DifficultyPreset ActivePreset { get; private set; }
        public int GeneratedObstacleCount { get; private set; }
        public int GeneratedItemCount { get; private set; }

        public void ConfigureReferences(
            Transform course,
            Transform slope,
            Transform obstacles,
            Transform items,
            Transform goal,
            SnowballController snowballController,
            SnowballCameraFollow camFollow,
            MocoAutopilot mocoAutopilot,
            Mesh cone,
            Material trunkMat,
            Material foliageMat,
            Material rockMat,
            Material snowPileMat,
            Material shieldMat,
            Material boostPadMat)
        {
            courseRoot = course;
            snowSlope = slope;
            obstaclesRoot = obstacles;
            itemsRoot = items;
            goalRoot = goal;
            snowball = snowballController;
            cameraFollow = camFollow;
            autopilot = mocoAutopilot;
            coneMesh = cone;
            treeTrunkMaterial = trunkMat;
            treeFoliageMaterial = foliageMat;
            rockMaterial = rockMat;
            snowPileMaterial = snowPileMat;
            shieldMaterial = shieldMat;
            boostPadMaterial = boostPadMat;
        }

        public DifficultyPreset GetPreset(CourseDifficulty difficulty)
        {
            switch (difficulty)
            {
                case CourseDifficulty.Easy:
                    return easyPreset;
                case CourseDifficulty.Hard:
                    return hardPreset;
                default:
                    return normalPreset;
            }
        }

        public DifficultyPreset BuildCourse(CourseDifficulty difficulty, int seed)
        {
            ResolveMissingReferences();

            DifficultyPreset preset = GetPreset(difficulty);
            ActivePreset = preset;
            LastUsedSeed = seed;

            ApplyCourseGeometry(preset);
            List<PlacedObstacle> placedObstacles = GenerateObstacles(preset, seed);
            GenerateItems(preset, seed, placedObstacles);

            if (autopilot != null)
            {
                autopilot.RefreshObstacles();
            }

            return preset;
        }

        private void ResolveMissingReferences()
        {
            if (courseRoot == null)
            {
                GameObject go = GameObject.Find("Course");
                if (go != null) courseRoot = go.transform;
            }

            if (snowSlope == null && courseRoot != null)
            {
                snowSlope = courseRoot.Find("SnowSlope");
            }

            if (obstaclesRoot == null)
            {
                GameObject go = GameObject.Find("Obstacles");
                if (go != null) obstaclesRoot = go.transform;
            }

            if (itemsRoot == null)
            {
                GameObject go = GameObject.Find("Items");
                if (go != null) itemsRoot = go.transform;
            }

            if (goalRoot == null)
            {
                GameObject go = GameObject.Find("Goal");
                if (go != null) goalRoot = go.transform;
            }

            if (snowball == null)
            {
                snowball = FindFirstObjectByType<SnowballController>();
            }

            if (cameraFollow == null)
            {
                cameraFollow = FindFirstObjectByType<SnowballCameraFollow>();
            }

            if (autopilot == null)
            {
                autopilot = FindFirstObjectByType<MocoAutopilot>();
            }
        }

        private void ApplyCourseGeometry(DifficultyPreset preset)
        {
            float rad = preset.slopeAngleDeg * Mathf.Deg2Rad;
            Vector3 slopeNormal = new Vector3(0f, Mathf.Cos(rad), Mathf.Sin(rad));
            Quaternion slopeRot = Quaternion.Euler(preset.slopeAngleDeg, 0f, 0f);
            float halfLen = preset.slopeLength * 0.5f;

            Vector3 slopeCenter = SlopeSurfacePoint(halfLen, 0f, preset.slopeAngleDeg) - slopeNormal * (slopeThickness * 0.5f);

            if (snowSlope != null)
            {
                snowSlope.position = slopeCenter;
                snowSlope.rotation = slopeRot;
                snowSlope.localScale = new Vector3(courseWidth, slopeThickness, preset.slopeLength);
            }

            if (courseRoot != null)
            {
                float wallOffsetX = courseWidth * 0.5f + wallThickness * 0.5f;
                UpdateWall(courseRoot.Find("LeftWall"),
                    SlopeSurfacePoint(halfLen, -wallOffsetX, preset.slopeAngleDeg) + slopeNormal * (wallHeight * 0.5f - 0.25f),
                    slopeRot, new Vector3(wallThickness, wallHeight, preset.slopeLength));

                UpdateWall(courseRoot.Find("RightWall"),
                    SlopeSurfacePoint(halfLen, wallOffsetX, preset.slopeAngleDeg) + slopeNormal * (wallHeight * 0.5f - 0.25f),
                    slopeRot, new Vector3(wallThickness, wallHeight, preset.slopeLength));

                UpdateWall(courseRoot.Find("StartBackWall"),
                    SlopeSurfacePoint(0.5f, 0f, preset.slopeAngleDeg) + slopeNormal * (wallHeight * 0.5f - 0.25f),
                    slopeRot, new Vector3(courseWidth + wallThickness * 2f, wallHeight, wallThickness));

                UpdateWall(courseRoot.Find("EndStopWall"),
                    SlopeSurfacePoint(preset.slopeLength - 0.5f, 0f, preset.slopeAngleDeg) + slopeNormal * (wallHeight * 0.5f - 0.25f),
                    slopeRot, new Vector3(courseWidth + wallThickness * 2f, wallHeight, wallThickness));

                UpdateZoneVisuals(courseRoot.Find("SnowZoneVisuals"), slopeCenter, slopeRot, preset.slopeLength);
            }

            if (goalRoot != null)
            {
                goalRoot.position = SlopeSurfacePoint(preset.goalDistance, 0f, preset.slopeAngleDeg);
            }

            if (snowball != null)
            {
                float startRadius = snowball.InitialDiameter * 0.5f + 0.05f;
                Vector3 startPos = SlopeSurfacePoint(startDistance, 0f, preset.slopeAngleDeg) + slopeNormal * startRadius;
                snowball.ResetStartTransform(startPos);
            }

            if (cameraFollow != null)
            {
                cameraFollow.ApplyDifficultyOffset(preset.cameraExtraOffset);
                cameraFollow.SnapToTarget();
            }
        }

        private void UpdateWall(Transform wall, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (wall == null) return;
            wall.position = pos;
            wall.rotation = rot;
            wall.localScale = scale;
        }

        private void UpdateZoneVisuals(Transform visualsRoot, Vector3 slopeCenter, Quaternion slopeRot, float length)
        {
            if (visualsRoot == null) return;

            SnowSurface surface = snowSlope != null ? snowSlope.GetComponent<SnowSurface>() : null;
            float halfCourseWidth = courseWidth * 0.5f;
            float deepHalf = surface != null ? Mathf.Clamp(surface.DeepSnowHalfWidth, 0.5f, halfCourseWidth - 1f) : 4f;
            float normalHalf = surface != null ? Mathf.Clamp(surface.NormalSnowHalfWidth, deepHalf + 0.5f, halfCourseWidth - 0.5f) : 8f;

            float thinWidth = halfCourseWidth - normalHalf;
            float normalWidth = normalHalf - deepHalf;
            float deepWidth = deepHalf * 2f;

            Vector3 right = slopeRot * Vector3.right;
            UpdateStrip(visualsRoot.Find("Zone_ThinIce_Left"), slopeCenter + right * -(normalHalf + thinWidth * 0.5f), slopeRot, new Vector3(thinWidth, slopeThickness, length));
            UpdateStrip(visualsRoot.Find("Zone_Normal_Left"), slopeCenter + right * -(deepHalf + normalWidth * 0.5f), slopeRot, new Vector3(normalWidth, slopeThickness, length));
            UpdateStrip(visualsRoot.Find("Zone_DeepSnow_Center"), slopeCenter, slopeRot, new Vector3(deepWidth, slopeThickness, length));
            UpdateStrip(visualsRoot.Find("Zone_Normal_Right"), slopeCenter + right * +(deepHalf + normalWidth * 0.5f), slopeRot, new Vector3(normalWidth, slopeThickness, length));
            UpdateStrip(visualsRoot.Find("Zone_ThinIce_Right"), slopeCenter + right * +(normalHalf + thinWidth * 0.5f), slopeRot, new Vector3(thinWidth, slopeThickness, length));
        }

        private static void UpdateStrip(Transform strip, Vector3 pos, Quaternion rot, Vector3 scale)
        {
            if (strip == null) return;
            strip.position = pos;
            strip.rotation = rot;
            strip.localScale = scale;
        }

        private List<PlacedObstacle> GenerateObstacles(DifficultyPreset preset, int seed)
        {
            if (obstaclesRoot == null)
            {
                GameObject go = new GameObject("Obstacles");
                obstaclesRoot = go.transform;
            }

            // Clear any pre-existing obstacles immediately so Autopilot does not collect stale objects
            for (int i = obstaclesRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = obstaclesRoot.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            System.Random rng = new System.Random(seed);
            List<PlacedObstacle> placed = new List<PlacedObstacle>();

            float minS = Mathf.Max(startDistance + 8f, startSafeDistance);
            float maxS = Mathf.Max(minS + segmentLength, preset.goalDistance - goalSafeDistance);
            float segLen = Mathf.Max(4f, segmentLength);
            float maxLateral = courseWidth * 0.5f - wallObstacleMargin;

            // Guarantee passable corridor wide enough for max-diameter snowball (3.5m)
            float minSafeCorridor = snowball != null ? snowball.MaxDiameter + 1.2f : 4.7f;
            float corridorHalfWidth = Mathf.Max(minSafeCorridor, preset.corridorWidth) * 0.5f;
            float corridorMaxCenter = Mathf.Max(0f, maxLateral - corridorHalfWidth);

            float corridorX = NextRange(rng, -corridorMaxCenter * 0.6f, corridorMaxCenter * 0.6f);
            int treeIndex = 0;
            int rockIndex = 0;

            for (float segStart = minS; segStart < maxS; segStart += segLen)
            {
                float segEnd = Mathf.Min(segStart + segLen, maxS);
                if (segEnd - segStart < 3f)
                {
                    break;
                }

                // Shift the guaranteed passable corridor smoothly from segment to segment
                float shift = NextRange(rng, -maxCorridorShiftPerSegment, maxCorridorShiftPerSegment);
                corridorX = Mathf.Clamp(corridorX + shift, -corridorMaxCenter, corridorMaxCenter);

                int minCount = Mathf.Max(0, preset.minObstaclesPerSegment);
                int maxCount = Mathf.Max(minCount, preset.maxObstaclesPerSegment);
                int count = rng.Next(minCount, maxCount + 1);

                for (int k = 0; k < count; k++)
                {
                    bool isTree = rng.NextDouble() < treeProbability;
                    float scale = isTree ? NextRange(rng, 0.95f, 1.25f) : NextRange(rng, 0.85f, 1.25f);
                    Vector3 rockScale = new Vector3(1.9f * scale, 1.35f * scale, 1.85f * scale);
                    float obsRadius = isTree ? (0.85f * scale) : (Mathf.Max(rockScale.x, rockScale.z) * 0.55f);

                    for (int attempt = 0; attempt < maxPlacementAttemptsPerObstacle; attempt++)
                    {
                        float candidateS = NextRange(rng, segStart + 0.8f, segEnd - 0.8f);
                        float candidateX = NextRange(rng, -maxLateral + obsRadius, maxLateral - obsRadius);

                        // Never intrude into the guaranteed passable corridor
                        if (Mathf.Abs(candidateX - corridorX) < corridorHalfWidth + obsRadius)
                        {
                            continue;
                        }

                        // Prevent overlap with any already-placed obstacle
                        if (OverlapsExisting(placed, candidateS, candidateX, obsRadius))
                        {
                            continue;
                        }

                        Vector3 groundPos = SlopeSurfacePoint(candidateS, candidateX, preset.slopeAngleDeg);
                        if (isTree)
                        {
                            treeIndex++;
                            CreateTree($"Tree_{treeIndex:00}", obstaclesRoot, groundPos, scale);
                        }
                        else
                        {
                            rockIndex++;
                            float rotY = NextRange(rng, 0f, 360f);
                            bool useSphere = rng.Next(0, 2) == 0;
                            CreateRock($"Rock_{rockIndex:00}", obstaclesRoot, groundPos, rockScale, rotY, useSphere);
                        }

                        placed.Add(new PlacedObstacle { S = candidateS, X = candidateX, Radius = obsRadius });
                        break;
                    }
                }
            }

            GeneratedObstacleCount = placed.Count;
            Physics.SyncTransforms();
            return placed;
        }

        private void GenerateItems(DifficultyPreset preset, int seed, List<PlacedObstacle> placedObstacles)
        {
            if (itemsRoot == null)
            {
                GameObject go = new GameObject("Items");
                itemsRoot = go.transform;
            }

            for (int i = itemsRoot.childCount - 1; i >= 0; i--)
            {
                GameObject child = itemsRoot.GetChild(i).gameObject;
                child.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(child);
                }
                else
                {
                    DestroyImmediate(child);
                }
            }

            // Use a deterministic derived seed so item counts never perturb obstacle placement
            int itemSeed;
            unchecked
            {
                itemSeed = seed * 31 + 17;
            }
            System.Random rng = new System.Random(itemSeed);
            List<PlacedObstacle> placedItems = new List<PlacedObstacle>();

            float minS = Mathf.Max(startDistance + 10f, startSafeDistance);
            float maxS = Mathf.Max(minS + 10f, preset.goalDistance - goalSafeDistance);
            float maxLateral = courseWidth * 0.5f - wallObstacleMargin - 1.0f;

            int totalPlaced = 0;
            totalPlaced += SpawnItemBatch(CourseItemType.SnowPile, Mathf.Max(0, snowPileCount), preset, rng, minS, maxS, maxLateral, placedObstacles, placedItems);
            totalPlaced += SpawnItemBatch(CourseItemType.Shield, Mathf.Max(0, shieldCount), preset, rng, minS, maxS, maxLateral, placedObstacles, placedItems);
            totalPlaced += SpawnItemBatch(CourseItemType.BoostPad, Mathf.Max(0, boostPadCount), preset, rng, minS, maxS, maxLateral, placedObstacles, placedItems);

            GeneratedItemCount = totalPlaced;
            Physics.SyncTransforms();
        }

        private int SpawnItemBatch(
            CourseItemType itemType,
            int count,
            DifficultyPreset preset,
            System.Random rng,
            float minS,
            float maxS,
            float maxLateral,
            List<PlacedObstacle> placedObstacles,
            List<PlacedObstacle> placedItems)
        {
            if (count <= 0)
            {
                return 0;
            }

            float itemRadius = itemType == CourseItemType.BoostPad ? 1.8f : 1.0f;
            float span = maxS - minS;
            float bandSize = span / count;
            int spawned = 0;

            for (int i = 0; i < count; i++)
            {
                float bandStart = minS + i * bandSize;
                float bandEnd = Mathf.Min(maxS, bandStart + bandSize);

                for (int attempt = 0; attempt < maxPlacementAttemptsPerItem; attempt++)
                {
                    float candidateS = NextRange(rng, bandStart + 0.5f, Mathf.Max(bandStart + 0.6f, bandEnd - 0.5f));
                    float candidateX = NextRange(rng, -maxLateral, maxLateral);

                    if (OverlapsList(placedObstacles, candidateS, candidateX, itemRadius, minItemObstacleClearance))
                    {
                        continue;
                    }

                    if (OverlapsList(placedItems, candidateS, candidateX, itemRadius, minItemSpacing))
                    {
                        continue;
                    }

                    Vector3 groundPos = SlopeSurfacePoint(candidateS, candidateX, preset.slopeAngleDeg);
                    CreateItemObject($"{itemType}_{i + 1:00}", itemType, groundPos, preset.slopeAngleDeg);
                    placedItems.Add(new PlacedObstacle { S = candidateS, X = candidateX, Radius = itemRadius });
                    spawned++;
                    break;
                }
            }

            return spawned;
        }

        private static bool OverlapsList(List<PlacedObstacle> list, float s, float x, float radius, float spacing)
        {
            for (int i = 0; i < list.Count; i++)
            {
                float ds = s - list[i].S;
                float dx = x - list[i].X;
                float minDist = radius + list[i].Radius + spacing;
                if (ds * ds + dx * dx < minDist * minDist)
                {
                    return true;
                }
            }
            return false;
        }

        private void CreateItemObject(string objName, CourseItemType itemType, Vector3 groundPos, float slopeAngleDeg)
        {
            float rad = slopeAngleDeg * Mathf.Deg2Rad;
            Vector3 slopeNormal = new Vector3(0f, Mathf.Cos(rad), Mathf.Sin(rad));
            Quaternion slopeRot = Quaternion.Euler(slopeAngleDeg, 0f, 0f);

            GameObject go;
            switch (itemType)
            {
                case CourseItemType.SnowPile:
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = objName;
                    go.transform.SetParent(itemsRoot, false);
                    go.transform.position = groundPos + slopeNormal * 0.25f;
                    go.transform.rotation = slopeRot;
                    go.transform.localScale = new Vector3(1.8f, 0.7f, 1.8f);
                    if (snowPileMaterial != null)
                    {
                        go.GetComponent<Renderer>().sharedMaterial = snowPileMaterial;
                    }
                    break;

                case CourseItemType.Shield:
                    go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    go.name = objName;
                    go.transform.SetParent(itemsRoot, false);
                    go.transform.position = groundPos + slopeNormal * 1.0f;
                    go.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
                    if (shieldMaterial != null)
                    {
                        go.GetComponent<Renderer>().sharedMaterial = shieldMaterial;
                    }
                    break;

                default: // BoostPad
                    go = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    go.name = objName;
                    go.transform.SetParent(itemsRoot, false);
                    go.transform.position = groundPos + slopeNormal * 0.08f;
                    go.transform.rotation = slopeRot;
                    go.transform.localScale = new Vector3(3.2f, 0.16f, 4.5f);
                    if (boostPadMaterial != null)
                    {
                        go.GetComponent<Renderer>().sharedMaterial = boostPadMaterial;
                    }
                    if (go.TryGetComponent(out BoxCollider boostBox))
                    {
                        boostBox.center = new Vector3(0f, 1.5f, 0f);
                        boostBox.size = new Vector3(1f, 4.0f, 1f);
                    }
                    break;
            }

            Collider col = go.GetComponent<Collider>();
            if (col != null)
            {
                col.isTrigger = true;
            }

            CourseItem item = go.AddComponent<CourseItem>();
            item.Configure(
                itemType,
                snowPileGrowthAmount,
                boostSpeedImpulse,
                boostMaxSpeedBonus,
                boostDuration,
                itemType == CourseItemType.Shield);
        }

        private bool OverlapsExisting(List<PlacedObstacle> placed, float s, float x, float radius)
        {
            for (int i = 0; i < placed.Count; i++)
            {
                float ds = s - placed[i].S;
                float dx = x - placed[i].X;
                float minDist = radius + placed[i].Radius + minObstacleSpacing;
                if (ds * ds + dx * dx < minDist * minDist)
                {
                    return true;
                }
            }
            return false;
        }

        private void CreateTree(string objName, Transform parent, Vector3 groundPos, float scale)
        {
            GameObject treeRoot = new GameObject(objName);
            treeRoot.transform.SetParent(parent, false);
            treeRoot.transform.position = groundPos - new Vector3(0f, 0.2f, 0f);
            treeRoot.transform.localScale = Vector3.one * scale;
            treeRoot.AddComponent<Obstacle>();

            CapsuleCollider col = treeRoot.AddComponent<CapsuleCollider>();
            col.center = new Vector3(0f, 2.0f, 0f);
            col.radius = 0.75f;
            col.height = 4.2f;

            GameObject trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            trunk.name = "Trunk";
            trunk.transform.SetParent(treeRoot.transform, false);
            trunk.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            trunk.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
            if (treeTrunkMaterial != null)
            {
                trunk.GetComponent<Renderer>().sharedMaterial = treeTrunkMaterial;
            }
            DestroyCollider(trunk);

            if (coneMesh != null)
            {
                CreateConeChild("FoliageLower", treeRoot.transform, new Vector3(0f, 1.5f, 0f), new Vector3(2.4f, 2.3f, 2.4f));
                CreateConeChild("FoliageUpper", treeRoot.transform, new Vector3(0f, 2.8f, 0f), new Vector3(1.8f, 2.0f, 1.8f));
            }
            else
            {
                GameObject fallbackFoliage = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                fallbackFoliage.name = "Foliage";
                fallbackFoliage.transform.SetParent(treeRoot.transform, false);
                fallbackFoliage.transform.localPosition = new Vector3(0f, 2.5f, 0f);
                fallbackFoliage.transform.localScale = new Vector3(2.2f, 2.6f, 2.2f);
                if (treeFoliageMaterial != null)
                {
                    fallbackFoliage.GetComponent<Renderer>().sharedMaterial = treeFoliageMaterial;
                }
                DestroyCollider(fallbackFoliage);
            }
        }

        private void CreateConeChild(string objName, Transform parent, Vector3 localPos, Vector3 localScale)
        {
            GameObject cone = new GameObject(objName, typeof(MeshFilter), typeof(MeshRenderer));
            cone.transform.SetParent(parent, false);
            cone.transform.localPosition = localPos;
            cone.transform.localScale = localScale;
            cone.GetComponent<MeshFilter>().sharedMesh = coneMesh;
            if (treeFoliageMaterial != null)
            {
                cone.GetComponent<MeshRenderer>().sharedMaterial = treeFoliageMaterial;
            }
        }

        private void CreateRock(string objName, Transform parent, Vector3 groundPos, Vector3 scale, float rotY, bool useSphere)
        {
            GameObject rock = GameObject.CreatePrimitive(useSphere ? PrimitiveType.Sphere : PrimitiveType.Cube);
            rock.name = objName;
            rock.transform.SetParent(parent, false);
            rock.transform.position = groundPos + new Vector3(0f, scale.y * 0.35f, 0f);
            rock.transform.rotation = Quaternion.Euler(10f, rotY, 8f);
            rock.transform.localScale = scale;
            if (rockMaterial != null)
            {
                rock.GetComponent<Renderer>().sharedMaterial = rockMaterial;
            }
            rock.AddComponent<Obstacle>();
        }

        private static void DestroyCollider(GameObject go)
        {
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying)
            {
                Destroy(col);
            }
            else
            {
                DestroyImmediate(col);
            }
        }

        private static Vector3 SlopeSurfacePoint(float distanceAlongSlope, float lateralX, float slopeAngleDeg)
        {
            float rad = slopeAngleDeg * Mathf.Deg2Rad;
            return new Vector3(lateralX, -distanceAlongSlope * Mathf.Sin(rad), distanceAlongSlope * Mathf.Cos(rad));
        }

        private static float NextRange(System.Random rng, float min, float max)
        {
            return min + (float)rng.NextDouble() * (max - min);
        }
    }
}
