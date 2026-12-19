using System;
using System.Collections.Generic;
using System.IO;
using SommyartGT.Audio;
using SommyartGT.Environment;
using SommyartGT.Racing;
using SommyartGT.UI;
using SommyartGT.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Builds the Lagos Grand Expressway scene from the Blender export
    /// (Art/Environments/Lagos: LagosGrandExpressway.glb, .json, Props.glb): URP materials,
    /// static mesh colliders on the road, shoulders and barriers, prop prefabs placed from the
    /// JSON, the TrackLayout (centre line, grid), checkpoints, lighting, weather and water.
    /// </summary>
    public static class TrackBuilder
    {
        public const string ArtDir = ProjectSetup.Root + "/Art/Environments/Lagos";
        public const string GlbPath = ArtDir + "/LagosGrandExpressway.glb";
        public const string JsonPath = ArtDir + "/LagosGrandExpressway.json";
        public const string PropsGlbPath = ArtDir + "/Props.glb";
        public const string ScenePath = ProjectSetup.ScenesDir + "/Track_LagosGrandExpressway.unity";
        public const string ViArtDir = ProjectSetup.Root + "/Art/Environments/VictoriaIsland";
        public const string ViGlbPath = ViArtDir + "/VictoriaIslandIkoyi.glb";
        public const string ViJsonPath = ViArtDir + "/VictoriaIslandIkoyi.json";
        public const string ViScenePath = ProjectSetup.ScenesDir + "/Track_VictoriaIslandIkoyi.unity";
        public const string PropPrefabDir = ProjectSetup.Root + "/Prefabs/Environment";
        public const string MatDir = ProjectSetup.Root + "/Materials/Environment";
        public const string TexDir = ProjectSetup.Root + "/Art/Textures/Environment";

        [Serializable]
        private class PropData { public string type; public float[] position; public float yaw; }
        [Serializable]
        private class GridData { public float[] position; public float yaw; }
        [Serializable]
        private class TrackJson
        {
            public string name; public string id; public float lengthMetres; public float roadWidth;
            public float drivableHalfWidth; public string attribution; public float[] centre; public GridData[] grid; public PropData[] props;
        }

        public const string EffectsMaterialPath = "Assets/_SommyartGT/Resources/Effects/M_ParticleUnlit.mat";

        /// <summary>
        /// Saves the URP particle material that tyre smoke, sparks and skid marks copy at runtime.
        /// Keeping it in Resources makes Unity ship the particle shader in builds.
        /// </summary>
        public static void EnsureEffectsMaterial()
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(EffectsMaterialPath) != null) return;
            System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(EffectsMaterialPath));
            var mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")) { name = "M_ParticleUnlit" };
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = 3000;
            AssetDatabase.CreateAsset(mat, EffectsMaterialPath);
        }
        [MenuItem("SommyartGT/Scenes/Rebuild Lagos Grand Expressway")]
        public static string Build() => BuildTrack(GlbPath, JsonPath, ScenePath, 1500f);

        /// <summary>The real-roads circuit made from OpenStreetMap data (Tools/OSM, build_osm_track.py).</summary>
        [MenuItem("SommyartGT/Scenes/Rebuild Victoria Island - Ikoyi")]
        public static string BuildVictoriaIsland() => BuildTrack(ViGlbPath, ViJsonPath, ViScenePath, 1900f);

        private static string BuildTrack(string glbPath, string jsonPath, string scenePath, float fogEnd)
        {
            // Never throw away unsaved edits in the editor; batch builds have nobody to ask.
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return "Track: cancelled, open scenes were left as they are";
            EnsureEffectsMaterial();
            var glb = AssetDatabase.LoadAssetAtPath<GameObject>(glbPath);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(jsonPath);
            if (glb == null || json == null) return $"Track: missing {glbPath} or {jsonPath}";
            TrackJson data = JsonUtility.FromJson<TrackJson>(json.text);

            Dictionary<string, Material> mats = EnsureMaterials();
            Dictionary<string, GameObject> props = EnsurePropPrefabs(mats);
            mats["Water"].SetTextureScale("_BaseMap", new Vector2(0.35f, 0.35f));   // long swells: one wave tile per ~57 m
            // Every prop type the layout asks for must exist, or the scene would ship without lamps and signs.
            var missingProps = new SortedSet<string>();
            foreach (PropData p in data.props) if (!props.ContainsKey(p.type)) missingProps.Add(p.type);
            if (missingProps.Count > 0)
                return $"Track: FAILED, {PropsGlbPath} has no prefab for: {string.Join(", ", missingProps)}";

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            VisualStyle.ApplyPostProcess();
            Light sun = SceneKit.AddSunSkyAndVolume(VisualStyle.SunEuler, VisualStyle.SunIntensity, VisualStyle.SunColour);
            if (RealTextures.Available)
            {
                // Real photographed sky; turn the sun to where the sun is in the photo.
                RenderSettings.skybox = RealTextures.Sky(out Vector3 toSun);
                toSun.y = Mathf.Clamp(toSun.y, 0.28f, 0.8f);    // afternoon sun: clear shadows, never overhead
                sun.transform.rotation = Quaternion.LookRotation(-toSun.normalized);
            }
            else
            {
                RenderSettings.skybox = VisualStyle.Sky();
            }
            RenderSettings.ambientIntensity = VisualStyle.DayAmbient;
            DynamicGI.UpdateEnvironment();   // ambient light and reflections come from the new sky
            RenderSettings.fogStartDistance = 120f;
            RenderSettings.fogEndDistance = fogEnd;
            RenderSettings.fogColor = VisualStyle.FogColour;   // distance fades into pale blue haze

            // Track geometry.
            var track = (GameObject)PrefabUtility.InstantiatePrefab(glb);
            track.name = data.id;
            int colliders = 0;
            foreach (MeshRenderer r in track.GetComponentsInChildren<MeshRenderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name : "";
                    if (mats.TryGetValue(key, out Material m)) slots[i] = m;
                }
                r.sharedMaterials = slots;
                GameObject go = r.gameObject;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic
                                                            | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
                string n = go.name;
                bool solid = n.StartsWith("ROAD_") || n.StartsWith("SHOULDER_") || n.StartsWith("BARRIER_")
                             || n.StartsWith("GROUND_") || n.StartsWith("CONCRETE_") || n.StartsWith("KERB_");
                if (solid)
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMaterial = n.StartsWith("BARRIER_") ? BarrierPhysicsMaterial() : null;
                    colliders++;
                }
                if (n.StartsWith("BLD_"))
                {
                    go.AddComponent<MeshCollider>();   // buildings are solid too (far from the road)
                    r.shadowCastingMode = ShadowCastingMode.On;
                }
                if (n.StartsWith("ROAD_") || n.StartsWith("SHOULDER_") || n.StartsWith("GROUND_") || n.StartsWith("WATER_")
                    || n.StartsWith("KERB_") || n.StartsWith("SIDEWALK_") || n.StartsWith("VERGE_") || n.StartsWith("DECOR_Start"))
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                }
                if (n.StartsWith("ROAD_") || n.StartsWith("SHOULDER_") || n.StartsWith("KERB_")) go.tag = "Untagged";
            }

            // Props from the JSON.
            var propRoot = new GameObject("Props").transform;
            int placed = 0;
            foreach (PropData p in data.props)
            {
                GameObject prefab = props[p.type];
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, propRoot);
                inst.transform.SetPositionAndRotation(new Vector3(p.position[0], p.position[1], p.position[2]),
                    Quaternion.Euler(0f, p.yaw, 0f));
                GameObjectUtility.SetStaticEditorFlags(inst, StaticEditorFlags.BatchingStatic);
                placed++;
            }
            SetBillboardArt(propRoot);

            // Racing line and grid.
            var layoutGo = new GameObject("TrackLayout");
            var layout = layoutGo.AddComponent<TrackLayout>();
            layout.trackId = data.id;
            layout.displayName = data.name;
            layout.attribution = data.attribution ?? "";
            layout.roadWidth = data.roadWidth;
            layout.drivableHalfWidth = data.drivableHalfWidth;
            layout.centre = new Vector3[data.centre.Length / 3];
            for (int i = 0; i < layout.centre.Length; i++)
            {
                layout.centre[i] = new Vector3(data.centre[i * 3], data.centre[i * 3 + 1], data.centre[i * 3 + 2]);
            }
            layout.grid = new TrackLayout.GridSlot[data.grid.Length];
            for (int i = 0; i < data.grid.Length; i++)
            {
                layout.grid[i] = new TrackLayout.GridSlot
                {
                    position = new Vector3(data.grid[i].position[0], data.grid[i].position[1], data.grid[i].position[2]),
                    yaw = data.grid[i].yaw
                };
            }
            layout.Build();

            // Weather, water and night lighting hooks.
            var envGo = new GameObject("Environment");
            var weather = envGo.AddComponent<WeatherController>();
            weather.sun = sun;
            weather.rainMaterial = RealTextures.Rain();
            if (RealTextures.Available)
            {
                weather.skySunset = RealTextures.SkyFor("industrial_sunset_02_puresky_2k", "M_Sky_Sunset", 0.42f, out Vector3 low);
                low.y = Mathf.Clamp(low.y, 0.22f, 0.32f);
                weather.sunsetSun = Quaternion.LookRotation(-low.normalized).eulerAngles;
                weather.skyOvercast = RealTextures.SkyFor("overcast_soil_puresky_1k", "M_Sky_Overcast", 0.95f, out _);
                weather.skyNight = RealTextures.SkyFor("qwantani_night_puresky_1k", "M_Sky_Night", 0.09f, out _);
            }
            weather.roadMaterial = mats["Road"];
            weather.shoulderMaterial = mats["Shoulder"];
            foreach (Transform t in track.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("WATER_")) t.gameObject.AddComponent<WaterSurface>();
            }

            Camera cam = SceneKit.AddMainCamera(layout.grid.Length > 0 ? layout.grid[0].position + new Vector3(0f, 3f, 0f) : Vector3.up * 3f);
            cam.farClipPlane = fogEnd + 300f;

            AddRaceSystems(layout, cam);

            // The geometry and the racing line come from two files: check they match before publishing.
            int offRoad = RacingLineOffRoad(layout);
            if (offRoad > 0)
                return $"Track: FAILED, {offRoad} racing-line points have no road at their height; {glbPath} and {jsonPath} are from different exports. The saved scene was not replaced.";

            bool saved = EditorSceneManager.SaveScene(scene, scenePath);
            if (saved) DriveTestSceneBuilder.AddToBuildSettings(scenePath);
            return saved
                ? $"Track: {scenePath} saved; {layout.centre.Length} samples, {layout.Length:0} m lap, {colliders} colliders, {placed} props"
                : "Track: FAILED to save scene";
        }

        /// <summary>Counts racing-line points (every 15 m) with no road surface within 0.6 m of their height.</summary>
        public static int RacingLineOffRoad(TrackLayout layout)
        {
            UnityEngine.Physics.SyncTransforms();
            int missing = 0;
            for (float d = 0f; d < layout.Length; d += 15f)
            {
                Vector3 p = layout.PointAt(d);
                bool ok = UnityEngine.Physics.Raycast(p + Vector3.up * 3f, Vector3.down, out RaycastHit hit, 8f)
                          && IsRoadSurface(hit.collider.name) && Mathf.Abs(hit.point.y - p.y) < 0.6f;
                if (!ok) missing++;
            }
            return missing;
        }

        public static bool IsRoadSurface(string name) =>
            name.StartsWith("ROAD_") || name.StartsWith("CONCRETE_") || name.StartsWith("KERB_");

        /// <summary>
        /// Race systems: the race manager spawns players and AI from RaceSession, with the HUD,
        /// pause and results screens. Playing the scene straight from the editor gives a quick race.
        /// </summary>
        private static void AddRaceSystems(TrackLayout layout, Camera cam)
        {
            var race = new GameObject("Race");
            race.AddComponent<RaceManager>().track = layout;
            race.AddComponent<RaceHud>();
            race.AddComponent<RaceScreens>();
            race.AddComponent<RaceAudio>();
            race.AddComponent<VisualQuality>();   // motion blur, car reflections, speed lines by graphics setting
            new GameObject("TouchControls").AddComponent<TouchControls>();   // removes itself unless on a touch device
        }

        private static PhysicsMaterial BarrierPhysicsMaterial()
        {
            string path = ProjectSetup.Root + "/Settings/Physics/PM_Barrier.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (pm != null) return pm;
            pm = new PhysicsMaterial("PM_Barrier")
            {
                dynamicFriction = 0.15f, staticFriction = 0.2f, bounciness = 0.1f,
                frictionCombine = PhysicsMaterialCombine.Minimum
            };
            AssetDatabase.CreateAsset(pm, path);
            return pm;
        }

        private static Dictionary<string, Material> EnsureMaterials()
        {
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Application.dataPath), TexDir));
            Texture2D road = TextureGen.Ensure(TexDir + "/T_Road_LagosWorn_BaseColor.png", 1024, 2048, SurfaceGen.Road);
            Texture2D flat = TextureGen.Ensure(TexDir + "/T_Flat_Normal.png", 4, 4, SurfaceGen.FlatNormal, normalMap: true);
            Texture2D concrete = TextureGen.Ensure(TexDir + "/T_Concrete_BaseColor.png", 256, 256, TextureGen.Concrete);
            Texture2D grass = TextureGen.Ensure(TexDir + "/T_Ground_BaseColor.png", 256, 256, TextureGen.Ground);
            Texture2D windows = TextureGen.Ensure(TexDir + "/T_Windows_BaseColor.png", 256, 256, TextureGen.Windows);
            Texture2D facade = TextureGen.Ensure(TexDir + "/T_FacadeSheet_BaseColor.png", 1024, 1024, SurfaceGen.Facade);
            Texture2D curtain = TextureGen.Ensure(TexDir + "/T_TowerSheet_BaseColor.png", 1024, 1024, SurfaceGen.Tower);
            Texture2D shopfront = TextureGen.Ensure(TexDir + "/T_ShopRow_BaseColor.png", 4096, 512, SurfaceGen.ShopRow);
            Texture2D balcony = TextureGen.Ensure(TexDir + "/T_BalconySheet_BaseColor.png", 1024, 1024, SurfaceGen.Balcony);
            Texture2D frond = TextureGen.Ensure(TexDir + "/T_PalmFrond_Cutout.png", 512, 1024, SurfaceGen.PalmFrond, cutout: true);
            Texture2D spray = TextureGen.Ensure(TexDir + "/T_LeafSpray_Cutout.png", 512, 512, SurfaceGen.LeafSpray, cutout: true);
            var sheet = new Vector2(1f / SurfaceGen.Bays, 1f / SurfaceGen.Bays);   // a wall sheet covers 4 bays by 4 floors
            Texture2D paving = TextureGen.Ensure(TexDir + "/T_Paver_BaseColor.png", 512, 512, SurfaceGen.Paver);
            Texture2D barrier = TextureGen.Ensure(TexDir + "/T_Barrier_BaseColor.png", 256, 1024, SurfaceGen.Barrier);
            Texture2D patches = TextureGen.Ensure(TexDir + "/T_GrassPatches_Detail.png", 256, 256, SurfaceGen.GrassPatches);
            Texture2D waves = TextureGen.Ensure(TexDir + "/T_Water_Waves_Normal.png", 256, 256, TextureGen.WaterNormal, normalMap: true);

            var mats = new Dictionary<string, Material>
            {
                ["Road"] = MaterialLibrary.Lit(MatDir + "/M_Road_Lagos.mat", new Color(1f, 0.94f, 0.85f), 0f, 0.20f, baseMap: road, normalMap: flat, tiling: new Vector2(1f, 10f / SurfaceGen.RoadTileMetres)),
                ["Shoulder"] = MaterialLibrary.Lit(MatDir + "/M_Shoulder.mat", new Color(0.78f, 0.78f, 0.76f), 0f, 0.1f, baseMap: concrete, tiling: new Vector2(1f, 4f)),
                ["Barrier"] = MaterialLibrary.Lit(MatDir + "/M_JerseyBarrier.mat", Color.white, 0f, 0.15f, baseMap: barrier, normalMap: flat),
                ["Concrete"] = MaterialLibrary.Lit(MatDir + "/M_Concrete_Bridge.mat", new Color(0.8f, 0.8f, 0.78f), 0f, 0.1f, baseMap: concrete, tiling: new Vector2(4f, 4f)),
                ["Ground"] = MaterialLibrary.Lit(MatDir + "/M_Ground_Lagos.mat", Color.white, 0f, 0.05f, baseMap: grass),
                ["Sand"] = MaterialLibrary.Lit(MatDir + "/M_Sand.mat", new Color(0.66f, 0.58f, 0.42f), 0f, 0.1f),
                ["Water"] = MaterialLibrary.Lit(MatDir + "/M_Lagoon_Water.mat", new Color(0.05f, 0.2f, 0.24f), 0.1f, 0.94f, normalMap: waves),
                ["Kerb"] = MaterialLibrary.Lit(MatDir + "/M_Kerb_Red.mat", new Color(0.78f, 0.08f, 0.07f), 0f, 0.35f),
                ["Paint_White"] = MaterialLibrary.Lit(MatDir + "/M_Paint_White.mat", new Color(0.92f, 0.92f, 0.92f), 0f, 0.4f),
                ["Paint_Black"] = MaterialLibrary.Lit(MatDir + "/M_Paint_Black.mat", new Color(0.03f, 0.03f, 0.03f), 0f, 0.4f),
                ["Paint_Green"] = MaterialLibrary.Lit(MatDir + "/M_Paint_NigerianGreen.mat", new Color(0f, 0.45f, 0.2f), 0f, 0.4f),
                ["Paint_Red"] = MaterialLibrary.Lit(MatDir + "/M_Paint_Red.mat", new Color(0.8f, 0.06f, 0.05f), 0f, 0.4f),
                ["Paint_Yellow"] = MaterialLibrary.Lit(MatDir + "/M_Paint_DanfoYellow.mat", new Color(0.96f, 0.72f, 0.04f), 0.1f, 0.5f),
                ["BuildingA"] = MaterialLibrary.Lit(MatDir + "/M_Building_Sandstone.mat", new Color(0.82f, 0.78f, 0.7f), 0f, 0.15f, baseMap: concrete, tiling: new Vector2(3f, 3f)),
                ["BuildingB"] = MaterialLibrary.Lit(MatDir + "/M_Building_BlueGlass.mat", new Color(0.35f, 0.5f, 0.6f), 0.6f, 0.85f),
                ["BuildingC"] = MaterialLibrary.Lit(MatDir + "/M_Building_White.mat", new Color(0.9f, 0.89f, 0.86f), 0f, 0.2f, baseMap: concrete, tiling: new Vector2(3f, 3f)),
                ["BuildingD"] = MaterialLibrary.Lit(MatDir + "/M_Building_Terracotta.mat", new Color(0.62f, 0.38f, 0.26f), 0f, 0.15f),
                ["Windows"] = MaterialLibrary.Lit(MatDir + "/M_Building_Windows.mat", Color.white, 0.5f, 0.9f, baseMap: windows, tiling: new Vector2(8f, 1f),
                    emission: new Color(0.25f, 0.22f, 0.15f)),
                ["Metal"] = MaterialLibrary.Lit(MatDir + "/M_Metal_Galvanised.mat", new Color(0.62f, 0.63f, 0.65f), 0.9f, 0.45f),
                ["Gold"] = MaterialLibrary.Lit(MatDir + "/M_Gold.mat", new Color(0.83f, 0.65f, 0.2f), 1f, 0.7f),
                ["Lamp"] = MaterialLibrary.Lit(MatDir + "/M_StreetLamp.mat", new Color(1f, 0.92f, 0.75f), 0f, 0.8f, emission: new Color(1f, 0.82f, 0.55f) * 2f),
                ["Bark"] = MaterialLibrary.Lit(MatDir + "/M_PalmBark.mat", new Color(0.4f, 0.3f, 0.2f), 0f, 0.1f),
                ["PalmFrond"] = MaterialLibrary.Leaf(MatDir + "/M_PalmFrond.mat", frond, Color.white),
                ["Foliage"] = MaterialLibrary.Leaf(MatDir + "/M_Foliage.mat", spray, Color.white),
                ["BillboardPanel"] = MaterialLibrary.Lit(MatDir + "/M_Billboard_Default.mat", Color.white, 0f, 0.3f),
                ["Glass"] = MaterialLibrary.Lit(MatDir + "/M_VehicleGlass_Dark.mat", new Color(0.05f, 0.07f, 0.08f), 0.2f, 0.95f),
                ["Tyre"] = MaterialLibrary.Lit(MatDir + "/M_Tyre_Prop.mat", new Color(0.03f, 0.03f, 0.03f), 0f, 0.1f),
                ["Shopfront"] = MaterialLibrary.Lit(MatDir + "/M_Shopfront.mat", Color.white, 0.1f, 0.5f, baseMap: shopfront, tiling: new Vector2(1f / 8f, 1f)),
                ["Paving"] = MaterialLibrary.Lit(MatDir + "/M_Paving.mat", Color.white, 0f, 0.15f, baseMap: paving),
                ["WaterTank"] = MaterialLibrary.Lit(MatDir + "/M_WaterTank.mat", new Color(0.05f, 0.05f, 0.06f), 0f, 0.45f),
                ["Balcony_White"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Balcony_White.mat", new Color(0.95f, 0.94f, 0.9f), 0f, 0.25f, baseMap: balcony, tiling: sheet),
                ["Balcony_Sand"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Balcony_Sand.mat", new Color(0.86f, 0.76f, 0.6f), 0f, 0.2f, baseMap: balcony, tiling: sheet),
                // Facades for the real OpenStreetMap buildings: one texture tile is one window bay by one floor.
                ["Facade_Sand"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Sand.mat", new Color(0.86f, 0.77f, 0.62f), 0f, 0.2f, baseMap: facade, tiling: sheet),
                ["Facade_White"] = MaterialLibrary.Lit(MatDir + "/M_Facade_White.mat", new Color(0.95f, 0.94f, 0.91f), 0f, 0.25f, baseMap: facade, tiling: sheet),
                ["Facade_Terracotta"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Terracotta.mat", new Color(0.90f, 0.66f, 0.52f), 0f, 0.2f, baseMap: facade, tiling: sheet),
                ["Facade_Cream"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Cream.mat", new Color(0.93f, 0.87f, 0.7f), 0f, 0.2f, baseMap: facade, tiling: sheet),
                ["Facade_Glass"] = MaterialLibrary.Lit(MatDir + "/M_Facade_Glass.mat", new Color(0.82f, 0.92f, 0.98f), 0.35f, 0.88f, baseMap: curtain, tiling: sheet,
                    emission: new Color(0.12f, 0.1f, 0.06f)),
                ["Ground_Urban"] = MaterialLibrary.Lit(MatDir + "/M_Ground_Urban.mat", new Color(0.66f, 0.62f, 0.55f), 0f, 0.08f, baseMap: concrete),
                ["Roof"] = MaterialLibrary.Lit(MatDir + "/M_Roof_Concrete.mat", new Color(0.6f, 0.58f, 0.55f), 0f, 0.1f, baseMap: concrete),
            };
            if (RealTextures.Available)
            {
                // Photo-scanned CC0 surfaces from Poly Haven on top of the lane markings and props.
                RealTextures.DressRoad(mats["Road"]);
                RealTextures.Dress(mats["Shoulder"], "concrete_floor_02", new Vector2(1f, 1.6f), new Color(0.92f, 0.88f, 0.80f));
                RealTextures.DressGrass(mats["Ground"], patches);
                RealTextures.Dress(mats["Concrete"], "concrete_floor_02", new Vector2(4f, 4f), new Color(0.88f, 0.88f, 0.86f));
                RealTextures.Dress(mats["Sand"], "coast_sand_01", new Vector2(40f, 40f), Color.white);
                // Open ground in the city: dusty laterite and sand, not lawn.
                RealTextures.Dress(mats["Ground_Urban"], "coast_sand_01", new Vector2(1f, 1f), new Color(0.80f, 0.74f, 0.66f));
            }
            return mats;
        }

        private static Dictionary<string, GameObject> EnsurePropPrefabs(Dictionary<string, Material> mats)
        {
            var result = new Dictionary<string, GameObject>();
            var kit = AssetDatabase.LoadAssetAtPath<GameObject>(PropsGlbPath);
            if (kit == null) return result;
            Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(Application.dataPath), PropPrefabDir));
            foreach (Transform child in kit.transform)
            {
                var mf = child.GetComponent<MeshFilter>();
                if (mf == null) continue;
                var go = new GameObject("PF_" + child.name);
                // Copy the mesh and children (sign lettering) without the kit's spread-out offsets.
                var copy = UnityEngine.Object.Instantiate(child.gameObject, go.transform);
                copy.name = child.name;
                copy.transform.localPosition = Vector3.zero;
                foreach (Renderer r in copy.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] != null && mats.TryGetValue(slots[i].name, out Material m)) slots[i] = m;
                    }
                    r.sharedMaterials = slots;
                }
                Bounds b = mf.sharedMesh.bounds;
                if (child.name == "Cone")
                {
                    var rb = go.AddComponent<Rigidbody>();
                    rb.mass = 3f;
                    var cc = go.AddComponent<CapsuleCollider>();
                    cc.center = new Vector3(0f, 0.36f, 0f); cc.height = 0.72f; cc.radius = 0.16f;
                }
                else
                {
                    var bc = copy.AddComponent<BoxCollider>();
                    bc.center = b.center;
                    bool trunk = child.name == "PalmTree" || child.name == "ShadeTree" || child.name == "StreetLight";
                    bc.size = trunk ? new Vector3(0.5f, b.size.y, 0.5f) : b.size;
                    if (child.name == "SignGantry" || child.name == "StreetLight" || child.name == "Bush") bc.enabled = false;   // poles matter; shrubs are soft
                }
                if (child.name == "StreetLight") AddLampLights(go);
                AddDistanceCull(go, child.name);
                string path = $"{PropPrefabDir}/PF_{child.name}.prefab";
                result[child.name] = PrefabUtility.SaveAsPrefabAsset(go, path);
                UnityEngine.Object.DestroyImmediate(go);
            }
            return result;
        }

        /// <summary>
        /// Roadside props stop drawing once they are only a few pixels tall. The quality preset's LOD bias
        /// scales the distance: a palm goes at about 290 m on Low and 580 m on Medium.
        /// </summary>
        private static void AddDistanceCull(GameObject prop, string name)
        {
            float smallest = name switch
            {
                "PalmTree" => 0.012f, "ShadeTree" => 0.012f, "StreetLight" => 0.012f,
                "Bush" => 0.008f, "Cone" => 0.006f, "Danfo" => 0.008f, _ => 0f
            };
            if (smallest <= 0f) return;
            var group = prop.AddComponent<LODGroup>();
            group.SetLODs(new[] { new LOD(smallest, prop.GetComponentsInChildren<Renderer>(true)) });
            group.RecalculateBounds();
        }

        private static void AddLampLights(GameObject light)
        {
            // Point lights for night races; StreetLightGroup switches them on with the headlights.
            foreach (float s in new[] { 1.8f, -1.8f })
            {
                var l = new GameObject("Lamp").AddComponent<Light>();
                l.transform.SetParent(light.transform, false);
                l.transform.localPosition = new Vector3(s, 9.6f, 0f);
                l.type = LightType.Point;
                l.range = 30f;
                l.intensity = 0f;
                l.color = new Color(1f, 0.8f, 0.55f);
                l.shadows = LightShadows.None;
            }
            light.AddComponent<StreetLamp>();
        }

        private static void SetBillboardArt(Transform props)
        {
            string[] files = { "key-art-banner.png", "logo-primary.png" };
            int k = 0;
            foreach (Transform t in props)
            {
                if (!t.name.StartsWith("PF_Billboard")) continue;
                Texture2D tex = BillboardTexture(files[k++ % files.Length]);
                if (tex == null) continue;
                string matPath = $"{MatDir}/M_Billboard_{Path.GetFileNameWithoutExtension(tex.name)}.mat";
                Material m = MaterialLibrary.Lit(matPath, Color.white, 0f, 0.35f, baseMap: tex, emission: new Color(0.25f, 0.25f, 0.25f));
                m.SetTexture("_EmissionMap", tex);
                foreach (Renderer r in t.GetComponentsInChildren<Renderer>())
                {
                    Material[] slots = r.sharedMaterials;
                    for (int i = 0; i < slots.Length; i++)
                    {
                        if (slots[i] != null && slots[i].name == "M_Billboard_Default") slots[i] = m;
                    }
                    r.sharedMaterials = slots;
                }
            }
        }

        private static Texture2D BillboardTexture(string file)
        {
            string target = $"{TexDir}/T_Billboard_{Path.GetFileNameWithoutExtension(file)}.png";
            var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(target);
            if (existing != null) return existing;
            string source = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)), "Documentation", "References", file);
            if (!File.Exists(source)) return null;
            File.Copy(source, Path.Combine(Path.GetDirectoryName(Application.dataPath), target), true);
            AssetDatabase.ImportAsset(target);
            return AssetDatabase.LoadAssetAtPath<Texture2D>(target);
        }
    }
}
