using UnityEditor;
using UnityEngine;

// Builds a small "sparkles" particle effect -- soft glowing dots drifting
// upwards -- and attaches it to every pickup prefab so items are easier to
// spot among the grass and leaves.
//
// The effect is its own prefab (Assets/Pickups/Effects/PickupSparkles.prefab)
// nested inside each pickup prefab, so tweaking that one prefab changes the
// sparkles on every item in every scene. It lives under the pickup's root, so
// it disappears together with the item when it's collected.
//
// Safe to run again: the texture, material and effect prefab are rebuilt in
// place (keeping their GUIDs, so nothing loses its link), and pickups that
// already have sparkles aren't given a second set.
public static class PickupSparkles
{
    const string PickupFolder = "Assets/Pickups";
    const string EffectsFolder = PickupFolder + "/Effects";
    const string TexturePath = EffectsFolder + "/SparkleDot.png";
    const string MaterialPath = EffectsFolder + "/Sparkle_Mat.mat";
    const string EffectPath = EffectsFolder + "/PickupSparkles.prefab";
    const string ChildName = "Sparkles";

    // Warm gold, so it reads as "magic/treasure" against the forest greens.
    static readonly Color SparkleColor = new Color(1f, 0.85f, 0.45f);

    [MenuItem("Tools/Treadmill/Pickups/Add Sparkles To Pickups")]
    static void RunFromMenu()
    {
        string report = BuildAndAttach();
        Debug.Log("[PickupSparkles] " + report);
        EditorUtility.DisplayDialog("Pickup sparkles", report, "OK");
    }

    // For running without the editor UI:
    //   Unity.exe -batchmode -projectPath <project> -executeMethod PickupSparkles.RunFromCommandLine -quit
    public static void RunFromCommandLine()
    {
        Debug.Log("[PickupSparkles] " + BuildAndAttach());
    }

    static string BuildAndAttach()
    {
        if (!AssetDatabase.IsValidFolder(EffectsFolder))
        {
            AssetDatabase.CreateFolder(PickupFolder, "Effects");
        }

        Texture2D dot = CreateDotTexture();
        Material material = CreateMaterial(dot);
        GameObject effect = CreateEffectPrefab(material);

        var report = new System.Text.StringBuilder("Sparkles effect saved to " + EffectPath + "\n\n");
        foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { PickupFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith(EffectsFolder)) continue;

            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponent<Pickup>() == null) continue; // only real pickups

            report.AppendLine($"{System.IO.Path.GetFileNameWithoutExtension(path)}: {AttachTo(path, effect)}");
        }

        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    static string AttachTo(string prefabPath, GameObject effect)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            if (root.transform.Find(ChildName) != null) return "already has sparkles";

            var sparkles = (GameObject)PrefabUtility.InstantiatePrefab(effect, root.transform);
            sparkles.name = ChildName;

            // Start at the bottom middle of the item's pickup area, so the dots
            // rise up through and around the model.
            BoxCollider box = null;
            foreach (BoxCollider candidate in root.GetComponents<BoxCollider>())
            {
                if (candidate.isTrigger) { box = candidate; break; }
            }
            sparkles.transform.localPosition = box != null
                ? box.center - new Vector3(0f, box.size.y / 2f, 0f)
                : Vector3.zero;
            sparkles.transform.localRotation = Quaternion.identity;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return "sparkles added";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // A soft round dot: white, with alpha fading smoothly from the centre to
    // the edge. The colour comes from the material and particles.
    static Texture2D CreateDotTexture()
    {
        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float half = (size - 1) / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                float a = Mathf.Clamp01(1f - d);
                a = a * a; // bright core, soft falloff
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        }
        System.IO.File.WriteAllBytes(TexturePath, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(TexturePath, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(TexturePath);
        importer.textureType = TextureImporterType.Default;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
    }

    // URP's unlit particle shader set to additive blending, so overlapping
    // dots brighten each other and read as glowing.
    static Material CreateMaterial(Texture2D dot)
    {
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        material.SetTexture("_BaseMap", dot);
        material.SetColor("_BaseColor", Color.white);

        // What URP's material inspector would set for Surface Type =
        // Transparent, Blending Mode = Additive. Created from code, nothing
        // runs that inspector, so the keywords and blend state are set by hand.
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
        material.SetFloat("_ZWrite", 0f);
        material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        material.SetOverrideTag("RenderType", "Transparent");

        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject CreateEffectPrefab(Material material)
    {
        var go = new GameObject("PickupSparkles");
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = 2f;
        main.loop = true;
        main.prewarm = true; // already sparkling when the scene starts
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.13f);
        main.startColor = new ParticleSystem.MinMaxGradient(SparkleColor, Color.white);
        main.gravityModifier = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        // Local: ignore the pickup's own scale (one model is scaled 3x), so
        // every item gets the same size of sparkles.
        main.scalingMode = ParticleSystemScalingMode.Local;
        main.maxParticles = 50;
        main.playOnAwake = true;

        var emission = ps.emission;
        emission.rateOverTime = 15f;

        // Dots start anywhere in a flat disc around the base of the item.
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.35f;
        shape.radiusThickness = 1f;
        shape.rotation = new Vector3(-90f, 0f, 0f); // lie flat
        shape.randomDirectionAmount = 1f;

        // The upward drift, in world space so the sparkles rise straight up
        // even on items tilted to match a slope.
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        velocity.y = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);

        // A little wobble, so they float rather than rise in straight lines.
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.15f;
        noise.frequency = 1.5f;
        noise.scrollSpeed = 0.5f;

        // Fade in, glow, fade out -- no popping in or out.
        var color = ps.colorOverLifetime;
        color.enabled = true;
        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f),
                    new GradientAlphaKey(0.8f, 0.7f), new GradientAlphaKey(0f, 1f) });
        color.color = new ParticleSystem.MinMaxGradient(fade);

        // Shrink slightly as they rise.
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, EffectPath);
        Object.DestroyImmediate(go);
        return prefab;
    }
}
