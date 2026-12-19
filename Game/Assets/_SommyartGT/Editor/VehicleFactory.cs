using System.Collections.Generic;
using System.IO;
using System.Linq;
using SommyartGT.Vehicles;
using UnityEditor;
using UnityEngine;

namespace SommyartGT.EditorTools
{
    /// <summary>
    /// Turns the Blender car exports (Art/Vehicles/&lt;id&gt;/&lt;id&gt;.glb, made by
    /// Tools/Blender/build_car.py) into drivable prefabs: URP materials, convex body collider,
    /// WheelColliders at the hubs, LODs, camera points, a VehicleSpec per car and the
    /// Resources/VehicleCatalog. Safe to run again; specs that already exist keep their tuning.
    /// </summary>
    public static class VehicleFactory
    {
        public const string ArtDir = ProjectSetup.Root + "/Art/Vehicles";
        public const string PrefabDir = ProjectSetup.Root + "/Prefabs/Vehicles";
        public const string SpecDir = ProjectSetup.Root + "/Settings/Vehicles";
        public const string MatDir = ProjectSetup.Root + "/Materials/Vehicles";
        public const string CatalogPath = ProjectSetup.Root + "/Resources/VehicleCatalog.asset";
        public const string BodyPhysicsMaterialPath = ProjectSetup.Root + "/Settings/Physics/PM_CarBody.asset";

        public static readonly string[] CarIds = { "SGT_Vanguard", "SGT_EkoR", "SGT_Zuma", "SGT_Harmattan", "SGT_Naija" };
        private static readonly string[] WheelNames = { "FL", "FR", "RL", "RR" };

        [MenuItem("SommyartGT/Vehicles/Build All Vehicle Prefabs")]
        public static string BuildAll()
        {
            Directory.CreateDirectory(ProjectPath(PrefabDir + "/Meshes"));
            Directory.CreateDirectory(ProjectPath(SpecDir));
            Directory.CreateDirectory(ProjectPath(Path.GetDirectoryName(BodyPhysicsMaterialPath)));
            AssetDatabase.Refresh();

            Dictionary<string, Material> mats = EnsureMaterials();
            PhysicsMaterial bodyPm = EnsureBodyPhysicsMaterial();
            var entries = new List<VehicleCatalog.Entry>();
            var log = new List<string>();
            // Check every model first, so a missing one leaves the existing catalog untouched.
            var missing = new List<string>();
            foreach (string id in CarIds)
                if (AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtDir}/{id}/{id}.glb") == null)
                    missing.Add($"{ArtDir}/{id}/{id}.glb");
            if (missing.Count > 0)
                throw new System.InvalidOperationException("Vehicle models missing, catalog not changed: " + string.Join(", ", missing));
            foreach (string id in CarIds)
            {
                string glb = $"{ArtDir}/{id}/{id}.glb";
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(glb);
                VehicleSpec spec = EnsureSpec(id);
                GameObject prefab = BuildPrefab(id, model, spec, mats, bodyPm);
                if (prefab == null || prefab.GetComponent<VehicleController>() == null)
                    throw new System.InvalidOperationException($"{id}: prefab was not saved, catalog not changed");
                entries.Add(new VehicleCatalog.Entry { spec = spec, prefab = prefab });
                log.Add($"{id}: prefab {AssetDatabase.GetAssetPath(prefab)}");
            }

            var catalog = AssetDatabase.LoadAssetAtPath<VehicleCatalog>(CatalogPath);
            if (catalog == null)
            {
                Directory.CreateDirectory(ProjectPath(Path.GetDirectoryName(CatalogPath)));
                catalog = ScriptableObject.CreateInstance<VehicleCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.cars = entries.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            log.Add($"Catalog: {entries.Count} cars");
            return string.Join("\n", log);
        }

        private static string ProjectPath(string assetPath) =>
            Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);

        /// <summary>Updates the shared car materials (paint, lights) without rebuilding the prefabs.</summary>
        public static void RefreshMaterials() { EnsureMaterials(); AssetDatabase.SaveAssets(); }

        private static Dictionary<string, Material> EnsureMaterials()
        {
            var mats = new Dictionary<string, Material>
            {
                ["Paint"] = MaterialLibrary.Lit(MatDir + "/M_Car_Paint.mat", Color.white, 0.55f, 0.86f),
                ["Glass"] = MaterialLibrary.Lit(MatDir + "/M_Car_Glass.mat", new Color(0.03f, 0.04f, 0.05f, 0.55f), 0f, 0.95f, transparent: true),
                ["Trim"] = MaterialLibrary.Lit(MatDir + "/M_Car_CarbonTrim.mat", new Color(0.02f, 0.02f, 0.022f), 0.25f, 0.55f),
                ["Chrome"] = MaterialLibrary.Lit(MatDir + "/M_Car_Chrome.mat", new Color(0.85f, 0.85f, 0.87f), 1f, 0.9f),
                ["LightFront"] = MaterialLibrary.Lit(MatDir + "/M_Car_LightFront.mat", new Color(0.9f, 0.92f, 0.95f), 0f, 0.9f, emission: new Color(1f, 0.97f, 0.9f) * 4f),
                ["LightRear"] = MaterialLibrary.Lit(MatDir + "/M_Car_LightRear.mat", new Color(0.5f, 0.02f, 0.02f), 0f, 0.8f, emission: new Color(0.75f, 0.05f, 0.04f) * 1.8f),
                ["Interior"] = MaterialLibrary.Lit(MatDir + "/M_Car_Interior.mat", new Color(0.05f, 0.05f, 0.055f), 0f, 0.2f),
                ["Tyre"] = MaterialLibrary.Lit(MatDir + "/M_Car_Tyre.mat", new Color(0.035f, 0.035f, 0.035f), 0f, 0.15f),
                ["Rim"] = MaterialLibrary.Lit(MatDir + "/M_Car_Rim.mat", new Color(0.72f, 0.73f, 0.75f), 1f, 0.7f),
                ["Caliper"] = MaterialLibrary.Lit(MatDir + "/M_Car_Caliper.mat", new Color(0.83f, 0.6f, 0.08f), 0.3f, 0.6f),
            };
            VisualStyle.ClearCoat(mats["Paint"]);
            mats["ContactShadow"] = ContactShadowMaterial();
            return mats;
        }

        private static Material ContactShadowMaterial()
        {
            Texture2D soft = TextureGen.Ensure(MatDir + "/T_ContactShadow.png", 64, 128, SurfaceGen.ContactShadow);
            Material m = MaterialLibrary.Lit(MatDir + "/M_Car_ContactShadow.mat", new Color(0f, 0f, 0f, 0.75f), 0f, 0f, transparent: true, baseMap: soft);
            m.SetFloat("_SpecularHighlights", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 0f);
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent - 50;   // under skid marks and smoke
            EditorUtility.SetDirty(m);
            return m;
        }

        private static PhysicsMaterial EnsureBodyPhysicsMaterial()
        {
            var pm = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(BodyPhysicsMaterialPath);
            if (pm != null) return pm;
            // Low friction so a car sliding along a barrier scrapes past instead of sticking.
            pm = new PhysicsMaterial("PM_CarBody")
            {
                dynamicFriction = 0.2f,
                staticFriction = 0.25f,
                bounciness = 0.05f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
                bounceCombine = PhysicsMaterialCombine.Average
            };
            AssetDatabase.CreateAsset(pm, BodyPhysicsMaterialPath);
            return pm;
        }

        // ------------------------------------------------------------------------------------
        // Specs: one character per car. Existing assets keep any hand tuning.
        // ------------------------------------------------------------------------------------
        public static VehicleSpec EnsureSpec(string id)
        {
            string path = $"{SpecDir}/Spec_{id}.asset";
            var spec = AssetDatabase.LoadAssetAtPath<VehicleSpec>(path);
            if (spec != null) return spec;
            spec = ScriptableObject.CreateInstance<VehicleSpec>();
            spec.carId = id;
            switch (id)
            {
                case "SGT_Vanguard":
                    spec.displayName = "SGT Vanguard";
                    spec.description = "Front-engine grand tourer. Balanced, forgiving and quick on the Lagos expressways.";
                    spec.defaultPaint = new Color(0.62f, 0.03f, 0.04f);
                    spec.price = 0;
                    break;
                case "SGT_EkoR":
                    spec.displayName = "SGT Eko R";
                    spec.description = "All-wheel-drive sports coupe. Huge traction out of slow corners and in the wet.";
                    spec.defaultPaint = new Color(0.08f, 0.30f, 0.62f);
                    spec.price = 0;
                    spec.mass = 1590f;
                    spec.drivetrain = Drivetrain.AllWheelDrive;
                    spec.awdFrontShare = 0.38f;
                    spec.torqueCurveNm = new[] { 360f, 470f, 540f, 560f, 560f, 540f, 500f, 440f };
                    spec.maxRpm = 7200f;
                    spec.torqueCurveRpm = new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6000f, 6800f, 7200f };
                    spec.autoShiftUpRpm = 6700f;
                    spec.forwardGrip = 1.5f;
                    spec.sidewaysGrip = 1.62f;
                    spec.centreOfMass = new Vector3(0f, 0.45f, 0.05f);
                    break;
                case "SGT_Zuma":
                    spec.displayName = "SGT Zuma";
                    spec.description = "Rear-engine sports car. Fierce traction, light nose: brake in a straight line.";
                    spec.defaultPaint = new Color(0.80f, 0.80f, 0.82f);
                    spec.price = 25000;
                    spec.mass = 1450f;
                    spec.centreOfMass = new Vector3(0f, 0.40f, -0.38f);
                    spec.maxRpm = 8400f;
                    spec.torqueCurveRpm = new[] { 1000f, 2500f, 4000f, 5500f, 6500f, 7500f, 8000f, 8400f };
                    spec.torqueCurveNm = new[] { 300f, 420f, 500f, 530f, 530f, 510f, 480f, 440f };
                    spec.autoShiftUpRpm = 8000f;
                    spec.launchRpm = 3800f;
                    spec.gearRatios = new[] { 3.6f, 2.4f, 1.8f, 1.42f, 1.18f, 1.0f, 0.86f };
                    spec.finalDrive = 3.5f;
                    spec.brakeBiasFront = 0.58f;
                    spec.forwardGrip = 1.6f;
                    spec.sidewaysGrip = 1.72f;
                    break;
                case "SGT_Harmattan":
                    spec.displayName = "SGT Harmattan";
                    spec.description = "Mid-engine supercar. Enormous power and a sharp, demanding balance.";
                    spec.defaultPaint = new Color(0.85f, 0.55f, 0.05f);
                    spec.price = 60000;
                    spec.mass = 1420f;
                    spec.centreOfMass = new Vector3(0f, 0.38f, -0.2f);
                    spec.maxRpm = 8600f;
                    spec.torqueCurveRpm = new[] { 1000f, 2500f, 4000f, 5500f, 6500f, 7500f, 8200f, 8600f };
                    spec.torqueCurveNm = new[] { 380f, 520f, 640f, 700f, 700f, 680f, 640f, 580f };
                    spec.autoShiftUpRpm = 8200f;
                    spec.launchRpm = 4000f;
                    spec.gearRatios = new[] { 3.1f, 2.15f, 1.62f, 1.3f, 1.1f, 0.95f, 0.82f };
                    spec.finalDrive = 3.9f;
                    spec.downforceCoefficient = 1.3f;
                    spec.forwardGrip = 1.65f;
                    spec.sidewaysGrip = 1.82f;
                    spec.differentialLock = 0.45f;
                    break;
                case "SGT_Naija":
                    spec.displayName = "SGT Naija GT";
                    spec.description = "Track-focused coupe in the national colours. Big wing, big grip, no compromise.";
                    spec.defaultPaint = new Color(0.0f, 0.45f, 0.18f);
                    spec.price = 90000;
                    spec.mass = 1390f;
                    spec.centreOfMass = new Vector3(0f, 0.38f, -0.05f);
                    spec.torqueCurveNm = new[] { 340f, 450f, 560f, 620f, 640f, 630f, 590f, 520f };
                    spec.maxRpm = 7800f;
                    spec.torqueCurveRpm = new[] { 1000f, 2000f, 3000f, 4000f, 5000f, 6200f, 7200f, 7800f };
                    spec.autoShiftUpRpm = 7400f;
                    spec.downforceCoefficient = 1.7f;
                    spec.aeroBalanceFront = 0.45f;
                    spec.forwardGrip = 1.72f;
                    spec.sidewaysGrip = 1.9f;
                    spec.rideFrequencyFront = 2.4f;
                    spec.rideFrequencyRear = 2.5f;
                    spec.antiRollFront = 12000f;
                    spec.antiRollRear = 9000f;
                    break;
            }
            AssetDatabase.CreateAsset(spec, $"{SpecDir}/Spec_{id}.asset");
            return spec;
        }

        // ------------------------------------------------------------------------------------
        // Prefab
        // ------------------------------------------------------------------------------------
        public static GameObject BuildPrefab(string id, GameObject model, VehicleSpec spec,
            Dictionary<string, Material> mats, PhysicsMaterial bodyPm)
        {
            var root = new GameObject("PF_" + id);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model) ?? Object.Instantiate(model);
            instance.name = "Model";
            instance.transform.SetParent(root.transform, false);

            // Materials by the Blender slot name.
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    string key = slots[i] != null ? slots[i].name.Replace(" (Instance)", "") : "";
                    if (mats.TryGetValue(key, out Material m)) slots[i] = m;
                }
                r.sharedMaterials = slots;
                r.shadowCastingMode = r.name.StartsWith("Caliper") ? UnityEngine.Rendering.ShadowCastingMode.Off
                    : UnityEngine.Rendering.ShadowCastingMode.On;
            }

            // Body collider: a readable copy of the Blender COL_Body hull.
            Transform col = Find(instance.transform, "COL_Body");
            var meshCopy = Object.Instantiate(col.GetComponent<MeshFilter>().sharedMesh);
            meshCopy.name = $"COL_{id}";
            string meshPath = $"{PrefabDir}/Meshes/COL_{id}.asset";
            AssetDatabase.DeleteAsset(meshPath);
            AssetDatabase.CreateAsset(meshCopy, meshPath);
            var bodyCollider = new GameObject("BodyCollider").AddComponent<MeshCollider>();
            bodyCollider.transform.SetParent(root.transform, false);
            bodyCollider.transform.SetPositionAndRotation(col.position, col.rotation);
            bodyCollider.sharedMesh = meshCopy;
            bodyCollider.convex = true;
            bodyCollider.sharedMaterial = bodyPm;
            // The hull is collision only: strip its renderer so it never draws or keeps a glTF material.
            Object.DestroyImmediate(col.GetComponent<MeshRenderer>());
            col.gameObject.SetActive(false);

            // Wheels.
            var controller = root.AddComponent<VehicleController>();
            controller.spec = spec;
            var colliders = new GameObject("WheelColliders").transform;
            colliders.SetParent(root.transform, false);
            for (int i = 0; i < 4; i++)
            {
                Transform hub = Find(instance.transform, "Wheel_" + WheelNames[i]);
                var wc = new GameObject("WC_" + WheelNames[i]).AddComponent<WheelCollider>();
                wc.transform.SetParent(colliders, false);
                wc.transform.position = hub.position + Vector3.up * spec.suspensionDistance * 0.5f;
                wc.radius = spec.wheelRadius;
                wc.suspensionDistance = spec.suspensionDistance;
                wc.mass = spec.wheelMass;
                controller.wheels[i] = wc;
                controller.wheelVisuals[i] = hub;
                controller.caliperVisuals[i] = Find(hub, "Caliper_" + WheelNames[i]);
            }
            controller.steeringWheel = Find(instance.transform, "SteeringWheel");

            var body = root.GetComponent<Rigidbody>();
            body.mass = spec.mass;
            body.centerOfMass = spec.centreOfMass;

            // Appearance.
            var look = root.AddComponent<VehicleAppearance>();
            var paintRenderers = new List<Renderer>();
            var paintSlots = new List<int>();
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                Material[] slots = r.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                {
                    if (slots[i] == mats["Paint"])
                    {
                        paintRenderers.Add(r);
                        paintSlots.Add(i);
                    }
                }
            }
            look.paintRenderers = paintRenderers.ToArray();
            look.paintSlots = paintSlots.ToArray();
            look.rimRenderers = instance.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Rim_")).ToArray();
            look.rimStyle0 = RimObjects(instance.transform, 0);
            look.rimStyle1 = RimObjects(instance.transform, 1);
            look.rimStyle2 = RimObjects(instance.transform, 2);
            look.spoilerLip = Find(instance.transform, "Spoiler_Lip")?.gameObject;
            look.spoilerWing = Find(instance.transform, "Spoiler_Wing")?.gameObject;
            look.rearLights = Find(instance.transform, "Lights_Rear")?.GetComponent<Renderer>();
            look.SetRimStyle(0);
            look.SetSpoiler(id == "SGT_Naija" ? 2 : 0);

            // LODs: the decimated body replaces the full body at a distance.
            Transform lodBody = Find(instance.transform, "Body_LOD1");
            Transform fullBody = Find(instance.transform, "Body");
            var all = instance.GetComponentsInChildren<Renderer>(true).Where(r => r.transform != col).ToArray();
            var lod0 = all.Where(r => r.transform != lodBody).ToArray();
            var lod1 = all.Where(r => r.transform != fullBody && r.name != "Interior" && r.name != "SteeringWheel"
                                      && !r.name.StartsWith("Caliper") && r.name != "Mirrors").ToArray();
            var lodGroup = instance.AddComponent<LODGroup>();
            lodGroup.SetLODs(new[] { new LOD(0.18f, lod0), new LOD(0.015f, lod1) });
            lodGroup.RecalculateBounds();
            if (lodBody != null) lodBody.gameObject.SetActive(true);

            // Soft shadow under the car, and body lean.
            var presence = root.AddComponent<CarPresence>();
            GameObject shadow = GameObject.CreatePrimitive(PrimitiveType.Quad);
            shadow.name = "ContactShadow";
            Object.DestroyImmediate(shadow.GetComponent<Collider>());
            shadow.transform.SetParent(root.transform, false);
            Vector3 size = fullBody.GetComponent<Renderer>().bounds.size;
            presence.shadowSize = new Vector2(size.x * 1.16f, size.z * 1.07f);
            shadow.transform.localPosition = new Vector3(0f, 0.03f, 0f);
            shadow.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            shadow.transform.localScale = new Vector3(presence.shadowSize.x, presence.shadowSize.y, 1f);
            var shadowRenderer = shadow.GetComponent<MeshRenderer>();
            shadowRenderer.sharedMaterial = mats["ContactShadow"];
            shadowRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shadowRenderer.receiveShadows = false;
            presence.contactShadow = shadowRenderer;

            // Camera points.
            Bounds bounds = fullBody.GetComponent<Renderer>().bounds;
            var points = new GameObject("CameraPoints").transform;
            points.SetParent(root.transform, false);
            AddPoint(points, "Chase", new Vector3(0f, 1.1f, 0f));
            AddPoint(points, "LookAhead", new Vector3(0f, 0.9f, 3f));
            AddPoint(points, "Bonnet", new Vector3(0f, bounds.max.y * 0.96f + 0.12f, bounds.max.z * 0.18f));
            AddPoint(points, "Bumper", new Vector3(0f, 0.5f, bounds.max.z + 0.05f));
            Vector3 wheelPos = controller.steeringWheel != null ? controller.steeringWheel.position : new Vector3(-0.38f, 0.9f, 0.4f);
            AddPoint(points, "Cockpit", wheelPos + new Vector3(0f, 0.2f, -0.5f));

            string prefabPath = $"{PrefabDir}/PF_{id}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject[] RimObjects(Transform model, int style)
        {
            return WheelNames.Select(w => Find(model, $"Rim_{w}_{style}")).Where(t => t != null).Select(t => t.gameObject).ToArray();
        }

        private static void AddPoint(Transform parent, string name, Vector3 local)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = local;
        }

        public static Transform Find(Transform root, string name)
        {
            if (root.name == name) return root;
            foreach (Transform child in root)
            {
                Transform found = Find(child, name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
