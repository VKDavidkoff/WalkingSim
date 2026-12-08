using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Scatters the firewood bundles and mushrooms randomly over the terrain around
// the player's start, so the level doesn't have to be dressed by hand.
//
// Everything it places goes under one "Scattered Pickups" object. Running it
// again replaces that batch (Ctrl+Z brings the old one back) and never touches
// pickups placed by hand elsewhere in the scene.
//
// A spot is only used if it is open ground: the terrain itself (not a rock,
// tree or roof), not too steep, above the water, and not too close to another
// pickup. Each item is tilted to sit flush with the slope and given a random
// turn so the copies don't all face the same way.
public class PickupScatter : EditorWindow
{
    const string ParentName = "Scattered Pickups";
    const string Folder = "Assets/Pickups";

    [System.Serializable]
    class Entry
    {
        public string prefabFile;
        public int count;
        public Entry(string prefabFile, int count) { this.prefabFile = prefabFile; this.count = count; }
    }

    // Single logs and mushrooms are common; bigger bundles rarer finds.
    List<Entry> entries = new List<Entry>
    {
        new Entry("WS_Firewood_Single.prefab", 20),
        new Entry("WS_Firewood_Double.prefab", 12),
        new Entry("WS_Firewood_Triple.prefab", 6),
        new Entry("WS_Edible_Shroom.prefab", 25),
    };

    float radius = 120f;
    float minSpacing = 4f;
    float maxSlope = 30f;
    int seed = 0; // 0 = a different layout every run

    [MenuItem("Tools/Treadmill/Pickups/Scatter Pickups...")]
    static void Open() => GetWindow<PickupScatter>("Scatter Pickups");

    void OnGUI()
    {
        EditorGUILayout.LabelField("How many of each", EditorStyles.boldLabel);
        foreach (Entry entry in entries)
        {
            entry.count = Mathf.Max(0, EditorGUILayout.IntField(entry.prefabFile.Replace(".prefab", ""), entry.count));
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Where", EditorStyles.boldLabel);
        radius = EditorGUILayout.FloatField(new GUIContent("Radius (m)", "Around the player's start position."), radius);
        minSpacing = EditorGUILayout.FloatField(new GUIContent("Min spacing (m)", "No two pickups closer than this."), minSpacing);
        maxSlope = EditorGUILayout.Slider(new GUIContent("Max slope (deg)"), maxSlope, 0f, 60f);
        seed = EditorGUILayout.IntField(new GUIContent("Seed", "0 = new layout every time. Any other number always gives the same layout."), seed);

        EditorGUILayout.Space();
        if (GUILayout.Button("Scatter", GUILayout.Height(30)))
        {
            string result = Scatter(entries, radius, minSpacing, maxSlope, seed);
            EditorUtility.DisplayDialog("Scatter Pickups", result, "OK");
        }
    }

    // For running without the editor UI:
    //   Unity.exe -batchmode -projectPath <project> -executeMethod PickupScatter.ScatterFromCommandLine -quit
    // Opens ForestLakeTest, scatters with the defaults above and saves the scene.
    public static void ScatterFromCommandLine()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/ForestLakeTest.unity");
        var window = CreateInstance<PickupScatter>();
        string result = Scatter(window.entries, window.radius, window.minSpacing, window.maxSlope, window.seed);
        DestroyImmediate(window);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[PickupScatter] " + result);
    }

    // Returns a short summary of what was placed.
    static string Scatter(List<Entry> entries, float radius, float minSpacing, float maxSlope, int seed)
    {
        // Works in both the desktop and the VR scene.
        PlayerPickupInteractor player = Object.FindObjectOfType<PlayerPickupInteractor>();
        if (player == null) return "There's no player (PlayerPickupInteractor) in the open scene to scatter around.";

        Vector3 center = player.transform.position;
        Terrain terrain = TerrainUnder(center);
        if (terrain == null) return "Couldn't find a terrain under the player.";

        float waterLevel = FindWaterLevel();
        Physics.SyncTransforms(); // edit mode: make sure colliders are where the scene says

        var random = seed == 0 ? new System.Random() : new System.Random(seed);

        GameObject old = GameObject.Find(ParentName);
        if (old != null) Undo.DestroyObjectImmediate(old);

        GameObject parent = new GameObject(ParentName);
        Undo.RegisterCreatedObjectUndo(parent, "Scatter Pickups");

        // Existing hand-placed pickups count for spacing too.
        var taken = new List<Vector3>();
        foreach (Pickup existing in Object.FindObjectsOfType<Pickup>()) taken.Add(existing.transform.position);
        taken.Add(center); // keep the spawn point itself clear

        var summary = new System.Text.StringBuilder();
        foreach (Entry entry in entries)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Folder}/{entry.prefabFile}");
            if (prefab == null)
            {
                summary.AppendLine($"{entry.prefabFile}: not found, skipped");
                continue;
            }

            int placed = 0;
            for (int attempt = 0; placed < entry.count && attempt < entry.count * 50; attempt++)
            {
                if (!TryFindSpot(terrain, center, radius, minSpacing, maxSlope, waterLevel, taken, random,
                                 out Vector3 point, out Vector3 normal))
                {
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.transform);
                float yaw = (float)random.NextDouble() * 360f;
                instance.transform.SetPositionAndRotation(
                    point, Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(0f, yaw, 0f));

                taken.Add(point);
                placed++;
            }
            summary.AppendLine($"{entry.prefabFile.Replace(".prefab", "")}: {placed} of {entry.count}");
        }

        EditorSceneManager.MarkSceneDirty(parent.scene);
        Selection.activeGameObject = parent;
        string water = float.IsNegativeInfinity(waterLevel) ? "no water found" : $"kept above water at {waterLevel:0.0} m";
        return $"Scattered within {radius:0} m of the player ({water}):\n{summary}Save the scene (Ctrl+S) to keep them.";
    }

    static bool TryFindSpot(Terrain terrain, Vector3 center, float radius, float minSpacing, float maxSlope,
                            float waterLevel, List<Vector3> taken, System.Random random,
                            out Vector3 point, out Vector3 normal)
    {
        point = normal = default;

        // Uniform over the disc (sqrt keeps the middle from getting crowded).
        double angle = random.NextDouble() * Mathf.PI * 2.0;
        double distance = System.Math.Sqrt(random.NextDouble()) * radius;
        float x = center.x + (float)(System.Math.Cos(angle) * distance);
        float z = center.z + (float)(System.Math.Sin(angle) * distance);

        // Stay on this terrain tile.
        Vector3 origin = terrain.GetPosition();
        Vector3 size = terrain.terrainData.size;
        if (x < origin.x || z < origin.z || x > origin.x + size.x || z > origin.z + size.z) return false;

        float groundY = terrain.SampleHeight(new Vector3(x, 0f, z)) + origin.y;
        if (groundY <= waterLevel + 0.2f) return false;

        // Cast down from well above: whatever is hit first must be the bare
        // terrain at ground height, not a rock, a building or a tree trunk.
        if (!Physics.Raycast(new Vector3(x, groundY + 50f, z), Vector3.down, out RaycastHit hit, 100f,
                             Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            return false;
        }
        if (!(hit.collider is TerrainCollider) || Mathf.Abs(hit.point.y - groundY) > 0.3f) return false;
        if (Vector3.Angle(hit.normal, Vector3.up) > maxSlope) return false;

        float spacingSq = minSpacing * minSpacing;
        foreach (Vector3 other in taken)
        {
            if ((other - hit.point).sqrMagnitude < spacingSq) return false;
        }

        point = hit.point;
        normal = hit.normal;
        return true;
    }

    static Terrain TerrainUnder(Vector3 position)
    {
        foreach (Terrain terrain in Terrain.activeTerrains)
        {
            if (terrain.terrainData == null) continue;
            Vector3 origin = terrain.GetPosition();
            Vector3 size = terrain.terrainData.size;
            if (position.x >= origin.x && position.z >= origin.z &&
                position.x <= origin.x + size.x && position.z <= origin.z + size.z)
            {
                return terrain;
            }
        }
        return null;
    }

    // The top of anything rendered with a water shader (the lake). Returns
    // -infinity if there's none, so nothing is excluded.
    static float FindWaterLevel()
    {
        float level = float.NegativeInfinity;
        foreach (Renderer renderer in Object.FindObjectsOfType<Renderer>())
        {
            foreach (Material material in renderer.sharedMaterials)
            {
                if (material == null || material.shader == null) continue;
                if (material.shader.name.IndexOf("water", System.StringComparison.OrdinalIgnoreCase) < 0) continue;
                level = Mathf.Max(level, renderer.bounds.max.y);
                break;
            }
        }
        return level;
    }
}
