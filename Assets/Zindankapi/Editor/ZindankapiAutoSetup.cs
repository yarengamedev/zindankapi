using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Rendering;
using HD = UnityEngine.Rendering.HighDefinition;

public class ZindankapiAutoSetup : AssetPostprocessor
{
    const string ModelFile = "Zindankapi.fbx";
    const string PrefabName = "Zindankapi_Scene.prefab";
    const float LumenPerBlenderWatt = 20f;
    const int Version = 6;

    static string VersionKey { get { return "Zindankapi.Version." + Application.dataPath; } }
    static int pomCount;

    static bool Pom(string set, out float cm, out float tile)
    {
        cm = 0f; tile = 1f;
        switch (set)
        {
            case "TravertineAshlar": cm = 2.5f; tile = 4f; return true;
            case "TravertineRubble": cm = 3.0f; tile = 4f; return true;
            case "Brick": cm = 1.8f; tile = 2f; return true;
            case "TerracottaTile": cm = 0.8f; tile = 2.4f; return true;
            case "WallWalkTile": cm = 0.8f; tile = 2.4f; return true;
            case "AlternatingMasonry": cm = 4.0f; tile = 3f; return true;
            case "StonePaving": cm = 1.5f; tile = 3f; return true;
            case "Cobblestone": cm = 1.2f; tile = 2f; return true;
            case "Earth": cm = 3.0f; tile = 6f; return true;
        }
        return false;
    }

    static readonly string[] Sets =
    {
        "TravertineAshlar", "TravertineRubble", "Brick", "TerracottaTile", "WallWalkTile", "AlternatingMasonry", "WoodFloor", "WoodDoor",
        "StonePaving", "Cobblestone", "Grass", "Iron", "RoofTile", "Marble", "Straw", "Earth", "Weeds",
    };

    static readonly KeyValuePair<string, KeyValuePair<string, float>>[] Textured =
    {
        T("M_TravertineAshlar", "TravertineAshlar", 3.2f), T("M_TravertineRubble", "TravertineRubble", 4.5f),
        T("M_Brick", "Brick", 2.2f), T("M_TerracottaTile", "TerracottaTile", 1.0f), T("M_TerracottaTileDiagonal", "TerracottaTile", 1.0f),
        T("M_WallWalkTile", "WallWalkTile", 1.0f), T("M_AlternatingMasonry", "AlternatingMasonry", 6.9f), T("M_WoodFloor", "WoodFloor", 0.5f),
        T("M_WoodDoor", "WoodDoor", 0.5f), T("M_StonePaving", "StonePaving", 1.9f), T("M_Cobblestone", "Cobblestone", 1.3f),
        T("M_Grass", "Grass", 7.4f), T("M_Iron", "Iron", 0.2f), T("M_RoofTile", "RoofTile", 1.0f), T("M_Marble", "Marble", 0.8f),
        T("M_Straw", "Straw", 0.5f), T("M_Earth", "Earth", 3.0f), T("M_Weeds", "Weeds", 0f),
    };

    static KeyValuePair<string, KeyValuePair<string, float>> T(string m, string s, float pom)
    {
        return new KeyValuePair<string, KeyValuePair<string, float>>(m, new KeyValuePair<string, float>(s, pom));
    }

    static string PrefKey { get { return "Zindankapi.TextureSize." + Application.dataPath; } }

    static long FreeBytes()
    {
        try { return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Application.dataPath))).AvailableFreeSpace; }
        catch { return long.MaxValue; }
    }

    static int TextureSize
    {
        get
        {
            int v = EditorPrefs.GetInt(PrefKey, 0);
            if (v == 0)
            {
                long free = FreeBytes();
                v = free >= 3L * 1024 * 1024 * 1024 ? 4096 : 2048;
                EditorPrefs.SetInt(PrefKey, v);
                if (v < 4096)
                    Debug.LogWarning("[Zindankapi] Only " + (free / 1048576) + " MB free. Textures are imported at 2048 " +
                                     "for now. After freeing disk space use Tools > Zindankapi > Set Textures To 4K");
            }
            return v;
        }
    }

    static bool IsOurTexture(string path)
    {
        path = path.Replace('\\', '/');
        if (!path.Contains("/Textures/T_")) return false;
        string file = Path.GetFileNameWithoutExtension(path);
        return Sets.Any(s => file.StartsWith("T_" + s + "_"));
    }

    static bool IsOurModel(string path)
    {
        return path.Replace('\\', '/').EndsWith("/Models/" + ModelFile);
    }

    void OnPreprocessTexture()
    {
        if (!IsOurTexture(assetPath)) return;
        var ti = (TextureImporter)assetImporter;
        string file = Path.GetFileNameWithoutExtension(assetPath);
        ti.maxTextureSize = TextureSize;
        ti.mipmapEnabled = true;
        ti.anisoLevel = 8;
        ti.wrapMode = TextureWrapMode.Repeat;
        ti.textureCompression = TextureImporterCompression.CompressedHQ;
        if (file.EndsWith("_Normal"))
        {
            ti.textureType = TextureImporterType.NormalMap;
        }
        else if (file.EndsWith("_Height"))
        {
            ti.textureType = TextureImporterType.SingleChannel;
            ti.sRGBTexture = false;
            var st = new TextureImporterSettings();
            ti.ReadTextureSettings(st);
            st.singleChannelComponent = TextureImporterSingleChannelComponent.Red;
            ti.SetTextureSettings(st);
        }
        if (file.StartsWith("T_Weeds_") && file.EndsWith("_BaseColor"))
        {
            ti.alphaIsTransparency = true;
            ti.mipMapsPreserveCoverage = true;
            ti.alphaTestReferenceValue = 0.45f;
        }
        else
        {
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = file.EndsWith("_BaseColor");
        }
    }

    void OnPreprocessModel()
    {
        if (!IsOurModel(assetPath)) return;
        var mi = (ModelImporter)assetImporter;
        mi.globalScale = 1f;
        mi.useFileScale = true;
        mi.importLights = false;
        mi.importCameras = false;
        mi.importVisibility = false;
        mi.importAnimation = false;
        mi.animationType = ModelImporterAnimationType.None;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importTangents = ModelImporterTangents.CalculateMikk;
        mi.addCollider = true;
        mi.generateSecondaryUV = true;
        mi.secondaryUVHardAngle = 88f;
        mi.secondaryUVPackMargin = 8f;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        mi.materialLocation = ModelImporterMaterialLocation.InPrefab;
    }

    static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
    {
        if (imported.Concat(moved).Any(p => IsOurModel(p) || IsOurTexture(p) || p.EndsWith("Zindankapi_lights.json")))
            Schedule();
    }

    [InitializeOnLoadMethod]
    static void OnLoad() { Schedule(); }

    static void Schedule()
    {
        EditorApplication.delayCall -= Run;
        EditorApplication.delayCall += Run;
    }

    static bool busy;

    static string FindModel()
    {
        return AssetDatabase.FindAssets("Zindankapi t:Model").Select(AssetDatabase.GUIDToAssetPath).FirstOrDefault(IsOurModel);
    }

    static void Run() { Setup(false); }

    static void Setup(bool force)
    {
        if (busy) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating) { Schedule(); return; }
        string model = FindModel();
        if (model == null) return;
        string root = Path.GetDirectoryName(Path.GetDirectoryName(model)).Replace('\\', '/');
        bool upgrade = EditorPrefs.GetInt(VersionKey, 1) < Version;
        force |= upgrade;
        busy = true;
        try
        {
            pomCount = 0;
            var mats = EnsureMaterials(root, force);
            if (mats == null) return;
            RemapIfNeeded(model, mats);
            EnsurePrefab(root, model, force);
            if (upgrade && pomCount >= 8)
            {
                EditorPrefs.SetInt(VersionKey, Version);
                Debug.Log("[Zindankapi] Update applied.");
            }
        }
        catch (Exception e)
        {
            Debug.LogError("[Zindankapi] Setup error: " + e);
        }
        finally { busy = false; }
    }

    static Texture2D Tex(string root, string set, string kind)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(root + "/Textures/T_" + set + "_" + kind + ".png");
    }

    static Texture2D FindAnywhere(string name)
    {
        string guid = AssetDatabase.FindAssets(name + " t:Texture2D")
            .FirstOrDefault(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)) == name);
        return guid == null ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(guid));
    }

    static Type HDMaterialType()
    {
        return Type.GetType("UnityEngine.Rendering.HighDefinition.HDMaterial, Unity.RenderPipelines.HighDefinition.Runtime");
    }

    static void Validate(Material m)
    {
        var t = HDMaterialType();
        var mi = t == null ? null : t.GetMethod("ValidateMaterial", BindingFlags.Public | BindingFlags.Static);
        if (mi != null) { mi.Invoke(null, new object[] { m }); return; }
        t = Type.GetType("UnityEditor.Rendering.HighDefinition.HDShaderUtils, Unity.RenderPipelines.HighDefinition.Editor");
        mi = t == null ? null : t.GetMethod("ResetMaterialKeywords", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static);
        if (mi != null) mi.Invoke(null, new object[] { m });
    }

    static void Emissive(Material m, Color c, float nits)
    {
        m.SetFloat("_UseEmissiveIntensity", 1f);
        m.SetFloat("_EmissiveIntensityUnit", 0f);
        m.SetColor("_EmissiveColorLDR", c);
        m.SetFloat("_EmissiveIntensity", nits);
        m.SetColor("_EmissiveColor", c.linear * nits);
    }

    static Material LoadOrCreate(string folder, string name, Shader sh, out bool created)
    {
        string path = folder + "/" + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        created = m == null;
        if (created)
        {
            m = new Material(sh) { name = name };
            AssetDatabase.CreateAsset(m, path);
        }
        return m;
    }

    static Dictionary<string, Material> EnsureMaterials(string root, bool force)
    {
        var sh = Shader.Find("HDRP/Lit");
        if (sh == null)
        {
            Debug.LogError("[Zindankapi] HDRP/Lit shader not found; the project must use HDRP.");
            return null;
        }
        string folder = root + "/Materials";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(root, "Materials");
        var made = new Dictionary<string, Material>();
        bool created;
        foreach (var kv in Textured)
        {
            string set = kv.Value.Key;
            var m = LoadOrCreate(folder, kv.Key, sh, out created);
            var bc = Tex(root, set, "BaseColor");
            bool missingTex = m.GetTexture("_BaseColorMap") == null && bc != null;
            if (created || force || missingTex)
            {
                m.shader = sh;
                m.SetTexture("_BaseColorMap", bc);
                m.SetColor("_BaseColor", Color.white);
                m.SetTexture("_NormalMap", Tex(root, set, "Normal"));
                m.SetFloat("_NormalScale", 1f);
                m.SetTexture("_MaskMap", Tex(root, set, "MaskMap"));
                m.SetFloat("_MetallicRemapMin", 0f); m.SetFloat("_MetallicRemapMax", 1f);
                m.SetFloat("_SmoothnessRemapMin", 0f); m.SetFloat("_SmoothnessRemapMax", 1f);
                m.SetFloat("_AORemapMin", 0f); m.SetFloat("_AORemapMax", 1f);
                var h = Tex(root, set, "Height") ?? FindAnywhere("T_" + set + "_Height");
                float pomCm, tileM;
                if (h != null && Pom(set, out pomCm, out tileM))
                {

                    m.SetTexture("_HeightMap", h);
                    m.SetFloat("_DisplacementMode", 2f);
                    m.SetFloat("_HeightMapParametrization", 1f);
                    m.SetFloat("_HeightPoMAmplitude", pomCm);
                    m.SetFloat("_HeightAmplitude", pomCm * 0.01f);
                    m.SetFloat("_HeightCenter", 1f);
                    m.SetFloat("_PPDPrimitiveLength", tileM);
                    m.SetFloat("_PPDPrimitiveWidth", tileM);
                    m.SetFloat("_PPDMinSamples", 8f);
                    m.SetFloat("_PPDMaxSamples", 32f);
                    m.SetFloat("_PPDLodThreshold", 6f);
                    m.SetFloat("_DisplacementLockObjectScale", 1f);
                    m.SetFloat("_DepthOffsetEnable", 1f);
                    pomCount++;
                }
                else
                {
                    m.SetFloat("_DisplacementMode", 0f);
                }
                Validate(m);
                EditorUtility.SetDirty(m);
            }
            made[kv.Key] = m;
        }

        Material ot;
        if (made.TryGetValue("M_Weeds", out ot) && ot != null)
        {
            ot.SetFloat("_AlphaCutoffEnable", 1f);
            ot.SetFloat("_AlphaCutoff", 0.45f);
            ot.SetFloat("_DoubleSidedEnable", 1f);
            ot.SetFloat("_DoubleSidedNormalMode", 1f);
            Validate(ot);
            EditorUtility.SetDirty(ot);
        }

        var glass = LoadOrCreate(folder, "M_Glass", sh, out created);
        if (created || force)
        {
            glass.SetFloat("_SurfaceType", 1f);
            glass.SetFloat("_BlendMode", 0f);
            glass.SetColor("_BaseColor", new Color(0.85f, 0.92f, 0.95f, 0.12f));
            glass.SetFloat("_Smoothness", 0.96f);
            glass.SetFloat("_Metallic", 0f);
            glass.SetFloat("_EnableBlendModePreserveSpecularLighting", 1f);
            var t = HDMaterialType();
            var st = t == null ? null : t.GetMethod("SetSurfaceType", new[] { typeof(Material), typeof(bool) });
            if (st != null) st.Invoke(null, new object[] { glass, true });
            Validate(glass);
            EditorUtility.SetDirty(glass);
        }
        made["M_Glass"] = glass;

        var redGlass = LoadOrCreate(folder, "M_GlassRed", sh, out created);
        if (created || force)
        {
            redGlass.SetColor("_BaseColor", new Color(0.5f, 0.02f, 0.01f, 1f));
            redGlass.SetFloat("_Smoothness", 0.8f);
            Emissive(redGlass, new Color(1f, 0.06f, 0.03f), 400f);
            Validate(redGlass);
            EditorUtility.SetDirty(redGlass);
        }
        made["M_GlassRed"] = redGlass;

        var flame = LoadOrCreate(folder, "M_Flame", sh, out created);
        if (created || force)
        {
            flame.SetColor("_BaseColor", new Color(1f, 0.55f, 0.2f, 1f));
            Emissive(flame, new Color(1f, 0.52f, 0.18f), 3000f);
            Validate(flame);
            EditorUtility.SetDirty(flame);
        }
        made["M_Flame"] = flame;

        var screen = LoadOrCreate(folder, "M_ScreenLight", sh, out created);
        if (created || force)
        {
            screen.SetColor("_BaseColor", new Color(0.03f, 0.03f, 0.035f, 1f));
            screen.SetFloat("_Smoothness", 0.88f);
            Emissive(screen, new Color(0.55f, 0.62f, 0.8f), 120f);
            Validate(screen);
            EditorUtility.SetDirty(screen);
        }
        made["M_ScreenLight"] = screen;
        AssetDatabase.SaveAssets();
        return made;
    }

    static void RemapIfNeeded(string modelPath, Dictionary<string, Material> mats)
    {
        var imp = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (imp == null) return;
        var map = imp.GetExternalObjectMap();
        bool changed = false;
        foreach (var kv in mats)
        {
            var id = new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key);
            UnityEngine.Object cur;
            if (!map.TryGetValue(id, out cur) || cur != kv.Value)
            {
                imp.AddRemap(id, kv.Value);
                changed = true;
            }
        }
        if (changed)
        {
            imp.SaveAndReimport();
            Debug.Log("[Zindankapi] " + mats.Count + " HDRP materials " + modelPath + " model.");
        }
    }

    [Serializable] class LightRecord { public string name; public string lightType; public float[] position; public float[] color; public float watts; public float radius; public float[] wallNormal; }
    [Serializable] class LightList { public LightRecord[] items; }

    static void EnsurePrefab(string root, string modelPath, bool force)
    {
        string path = root + "/" + PrefabName;
        if (!force && AssetDatabase.LoadAssetAtPath<GameObject>(path) != null) return;
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null) return;
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(root + "/Data/Zindankapi_lights.json");
        var hdType = Type.GetType("UnityEngine.Rendering.HighDefinition.HDAdditionalLightData, Unity.RenderPipelines.HighDefinition.Runtime");

        var preview = EditorSceneManager.NewPreviewScene();
        try
        {
            var top = ObjectFactory.CreateGameObject(preview, HideFlags.None, "Zindankapi_Scene");
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
            inst.transform.SetParent(top.transform, false);
            int n = 0;
            if (json != null)
            {
                var lights = ObjectFactory.CreateGameObject(preview, HideFlags.None, "Lights");
                lights.transform.SetParent(top.transform, false);
                var list = JsonUtility.FromJson<LightList>("{\"items\":" + json.text + "}");
                var soot = EnsureSootMaterial(root);
                var sootRoot = ObjectFactory.CreateGameObject(preview, HideFlags.None, "SootDecals");
                sootRoot.transform.SetParent(top.transform, false);
                foreach (var k in list.items)
                {
                    var go = ObjectFactory.CreateGameObject(preview, HideFlags.None, k.name);
                    go.transform.SetParent(lights.transform, false);
                    go.transform.localPosition = new Vector3(k.position[0], k.position[1], k.position[2]);
                    var l = ObjectFactory.AddComponent<Light>(go);
                    l.type = LightType.Point;
                    l.color = new Color(k.color[0], k.color[1], k.color[2]);
                    bool torch = k.name.StartsWith("Torch_");
                    bool oilLamp = k.name.StartsWith("OilLamp_");
                    l.range = torch ? 6f : (oilLamp ? 3f : 10f);
                    if ((torch || oilLamp) && FlickerType != null && go.GetComponent(FlickerType) == null) go.AddComponent(FlickerType);
                    l.shadows = LightShadows.Soft;
                    float lm = k.watts * LumenPerBlenderWatt;
                    l.lightUnit = UnityEngine.Rendering.LightUnit.Lumen;
                    l.intensity = lm;
                    if (hdType != null)
                    {
                        var hd = go.GetComponent(hdType) ?? go.AddComponent(hdType);
                        var rad = hdType.GetProperty("shapeRadius");
                        if (rad != null && rad.CanWrite) rad.SetValue(hd, Mathf.Max(0.02f, k.radius), null);
                    }
                    if (torch && soot != null && k.wallNormal != null && k.wallNormal.Length == 3)
                    {

                        var nrm = new Vector3(k.wallNormal[0], k.wallNormal[1], k.wallNormal[2]);
                        if (nrm.sqrMagnitude > 0.25f)
                        {
                            nrm.Normalize();
                            var d = ObjectFactory.CreateGameObject(preview, HideFlags.None, "Soot_" + n.ToString("00"));
                            d.transform.SetParent(sootRoot.transform, false);
                            d.transform.localPosition = go.transform.localPosition - nrm * 0.2f + Vector3.up * 0.38f;
                            d.transform.localRotation = Quaternion.LookRotation(-nrm, Vector3.up);
                            var dp = ObjectFactory.AddComponent<HD.DecalProjector>(d);
                            dp.material = soot;
                            dp.pivot = Vector3.zero;
                            dp.size = new Vector3(0.8f, 1.4f, 0.3f);
                            dp.drawDistance = 80f;
                            dp.fadeFactor = 0.95f;
                            dp.startAngleFade = 65f;
                            dp.endAngleFade = 85f;
                        }
                    }
                    n++;
                }
            }
            BuildAtmosphere(root, preview, top.transform);
            PrefabUtility.SaveAsPrefabAsset(top, path);
            Debug.Log("[Zindankapi] Ready: " + path + " (model + " + n + " lights). Drag it into a scene at (0,0,0).");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    static Type flickerType;
    static Type FlickerType
    {
        get
        {
            if (flickerType == null)
                flickerType = AppDomain.CurrentDomain.GetAssemblies().Select(a => a.GetType("TorchFlicker")).FirstOrDefault(t => t != null);
            return flickerType;
        }
    }

    static Material EnsureSootMaterial(string root)
    {
        var tex = Tex(root, "Soot", "BaseColor");
        var sh = Shader.Find("HDRP/Decal");
        if (tex == null || sh == null) return null;
        string path = root + "/Materials/M_Soot.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseColorMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_DecalBlend", 1f);
        m.SetFloat("_AffectAlbedo", 1f);
        m.SetFloat("_AffectNormal", 0f);
        m.SetFloat("_AffectAO", 0f);
        m.SetFloat("_AffectMetal", 0f);
        m.SetFloat("_AffectSmoothness", 0f);
        m.SetFloat("_AffectEmission", 0f);
        Validate(m);
        EditorUtility.SetDirty(m);
        return m;
    }

    static VolumeProfile MakeProfile(string root, string name, Action<VolumeProfile> fill)
    {
        string folder = root + "/Settings";
        if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(root, "Settings");
        string path = folder + "/" + name + ".asset";
        if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(path) != null) AssetDatabase.DeleteAsset(path);
        var p = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(p, path);
        fill(p);
        foreach (var c in p.components)
        {
            c.name = c.GetType().Name;
            c.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
            AssetDatabase.AddObjectToAsset(c, p);
        }
        EditorUtility.SetDirty(p);
        AssetDatabase.SaveAssets();
        return p;
    }

    static void LocalVolume(Scene s, Transform parent, string name, VolumeProfile prof, Vector3 c, Vector3 size)
    {

        var go = ObjectFactory.CreateGameObject(s, HideFlags.None, name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(-c.x, c.z, -c.y);
        var bc = ObjectFactory.AddComponent<BoxCollider>(go);
        bc.isTrigger = true;
        bc.size = new Vector3(size.x, size.z, size.y);
        var v = ObjectFactory.AddComponent<Volume>(go);
        v.isGlobal = false;
        v.priority = 20f;
        v.blendDistance = 1.5f;
        v.sharedProfile = prof;
    }

    static void BuildAtmosphere(string root, Scene s, Transform top)
    {
        var globalProfile = MakeProfile(root, "Zindankapi_Atmosphere_Global", p =>
        {
            var ex = p.Add<HD.Exposure>(true);
            ex.mode.value = HD.ExposureMode.AutomaticHistogram;
            ex.limitMin.value = 1.5f;
            ex.limitMax.value = 15f;
            ex.compensation.value = 0f;
            ex.adaptationMode.value = HD.AdaptationMode.Progressive;
            ex.adaptationSpeedDarkToLight.value = 1.2f;
            ex.adaptationSpeedLightToDark.value = 0.8f;
            var tm = p.Add<HD.Tonemapping>(true);
            tm.mode.value = HD.TonemappingMode.ACES;
            var bl = p.Add<HD.Bloom>(true);
            bl.intensity.value = 0.12f;
            bl.scatter.value = 0.65f;
            bl.threshold.value = 1f;
            var ao = p.Add<HD.ScreenSpaceAmbientOcclusion>(true);
            ao.intensity.value = 1.4f;
            ao.radius.value = 1.5f;
            ao.directLightingStrength.value = 0.3f;
            var cs = p.Add<HD.ContactShadows>(true);
            cs.enable.value = true;
            cs.length.value = 0.15f;
            var gi = p.Add<HD.GlobalIllumination>(true);
            gi.enable.value = true;
            var ssr = p.Add<HD.ScreenSpaceReflection>(true);
            ssr.enabled.value = true;
            var fog = p.Add<HD.Fog>(true);
            fog.enabled.value = true;
            fog.meanFreePath.value = 300f;
            fog.maximumHeight.value = 60f;
            fog.enableVolumetricFog.value = true;
            fog.albedo.value = new Color(0.92f, 0.9f, 0.86f);
            fog.depthExtent.value = 80f;
            var ca = p.Add<HD.ColorAdjustments>(true);
            ca.contrast.value = 8f;
            ca.saturation.value = -10f;
            var vg = p.Add<HD.Vignette>(true);
            vg.intensity.value = 0.2f;
            vg.smoothness.value = 0.4f;
        });
        var interior = MakeProfile(root, "Zindankapi_Atmosphere_Interior", p =>
        {
            var ex = p.Add<HD.Exposure>(true);
            ex.mode.value = HD.ExposureMode.AutomaticHistogram;
            ex.limitMin.value = 1.5f;
            ex.limitMax.value = 15f;
            ex.compensation.value = -1.1f;
            ex.adaptationMode.value = HD.AdaptationMode.Progressive;
            ex.adaptationSpeedDarkToLight.value = 1.2f;
            ex.adaptationSpeedLightToDark.value = 0.8f;
            var ca = p.Add<HD.ColorAdjustments>(true);
            ca.contrast.value = 14f;
            ca.saturation.value = -14f;
            ca.colorFilter.value = new Color(1f, 0.92f, 0.82f);
            var vg = p.Add<HD.Vignette>(true);
            vg.intensity.value = 0.3f;
            vg.smoothness.value = 0.45f;
            var ilc = p.Add<HD.IndirectLightingController>(true);
            ilc.indirectDiffuseLightingMultiplier.value = 0.1f;
            ilc.reflectionLightingMultiplier.value = 0.08f;
            var fog = p.Add<HD.Fog>(true);
            fog.enabled.value = true;
            fog.meanFreePath.value = 14f;
            fog.baseHeight.value = -5f;
            fog.maximumHeight.value = 20f;
            fog.enableVolumetricFog.value = true;
            fog.albedo.value = new Color(0.6f, 0.52f, 0.44f);
            fog.depthExtent.value = 30f;
            var ao = p.Add<HD.ScreenSpaceAmbientOcclusion>(true);
            ao.intensity.value = 2.6f;
            ao.radius.value = 1f;
            ao.directLightingStrength.value = 0.4f;
        });
        var atmosphere = ObjectFactory.CreateGameObject(s, HideFlags.None, "Atmosphere");
        atmosphere.transform.SetParent(top, false);
        var gv = ObjectFactory.AddComponent<Volume>(atmosphere);
        gv.isGlobal = true;
        gv.priority = 10f;
        gv.sharedProfile = globalProfile;
        LocalVolume(s, atmosphere.transform, "Interior_Dungeon", interior, new Vector3(-12.4f, 0.5f, -2.2f), new Vector3(29.2f, 9.4f, 3.4f));
        LocalVolume(s, atmosphere.transform, "Interior_DungeonStairs", interior, new Vector3(1.0f, 8.0f, -0.6f), new Vector3(1.6f, 6.4f, 5.6f));
        LocalVolume(s, atmosphere.transform, "Interior_KanliKuyu", interior, new Vector3(13.8f, 14.6f, 1.9f), new Vector3(5f, 5f, 3.8f));
        LocalVolume(s, atmosphere.transform, "Interior_InnerTower", interior, new Vector3(24f, 14.4f, 6.9f), new Vector3(6.8f, 10.6f, 13.6f));
        LocalVolume(s, atmosphere.transform, "Interior_NorthwestTower", interior, new Vector3(-4.1f, 17.95f, 2.9f), new Vector3(4.3f, 7f, 5.6f));
    }

    [MenuItem("Tools/Zindankapi/Rebuild Materials And Prefab")]
    static void MenuRebuild() { Setup(true); }

    [MenuItem("Tools/Zindankapi/Set Textures To 4K")]
    static void Menu4K() { SetSizeAndReimport(4096); }

    [MenuItem("Tools/Zindankapi/Set Textures To 2K")]
    static void Menu2K() { SetSizeAndReimport(2048); }

    static void SetSizeAndReimport(int size)
    {
        EditorPrefs.SetInt(PrefKey, size);
        var paths = AssetDatabase.FindAssets("T_ t:Texture2D").Select(AssetDatabase.GUIDToAssetPath).Where(IsOurTexture).ToList();
        AssetDatabase.StartAssetEditing();
        try { foreach (var p in paths) AssetDatabase.ImportAsset(p, ImportAssetOptions.ForceUpdate); }
        finally { AssetDatabase.StopAssetEditing(); }
        Debug.Log("[Zindankapi] " + paths.Count + " textures " + size + " reimported.");
    }
}
