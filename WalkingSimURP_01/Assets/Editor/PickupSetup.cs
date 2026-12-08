using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor tools for the collecting mechanic:
//   - builds the placeholder TestPickup prefab (a 0.5m sphere) to drag into
//     the scene as many times as wanted;
//   - turns the real models in Assets/Pickups (firewood bundles, mushroom)
//     into pickups worth the right number of units;
//   - gives the open scene's Player_Tread the E-to-pick-up ability.
//
// The prefab's pivot is at the bottom of the sphere, so dropping it onto the
// terrain in the Scene view leaves it resting on the ground rather than half
// buried. The sphere is a child ("Model"), so it can later be swapped for a
// real flower or rock model without touching the Pickup on the root.
public static class PickupSetup
{
    const string Folder = "Assets/Pickups";
    const string PrefabPath = Folder + "/TestPickup.prefab";
    const string MaterialPath = Folder + "/TestPickup_Mat.mat";

    const float Diameter = 0.5f;

    // Bright, so it stands out against the forest greens and browns.
    static readonly Color PlaceholderColor = new Color(1f, 0.75f, 0.2f);

    [MenuItem("Tools/Treadmill/Pickups/Create Test Pickup Prefab")]
    static void CreateFromMenu()
    {
        GameObject prefab = CreateTestPickupPrefab();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"[PickupSetup] Saved {PrefabPath}. Drag it into the scene wherever you want items.");
    }

    [MenuItem("Tools/Treadmill/Pickups/Add Pickup Ability To Player")]
    static void AddToPlayerFromMenu()
    {
        string problem = AddPickupAbilityToPlayer();
        if (problem != null)
        {
            EditorUtility.DisplayDialog("Couldn't add pickups to the player", problem, "OK");
            return;
        }
        Debug.Log("[PickupSetup] Player_Tread can now pick up items with E. Save the scene (Ctrl+S) to keep it.");
    }

    // The real pickup models in Assets/Pickups, and what each is worth. The
    // three firewood bundles share one id so they add up to a single count.
    static readonly (string file, string itemId, string displayName, int amount)[] ModelPickups =
    {
        ("WS_Firewood_Single.prefab", "firewood", "Firewood", 1),
        ("WS_Firewood_Double.prefab", "firewood", "Firewood", 2),
        ("WS_Firewood_Triple.prefab", "firewood", "Firewood", 3),
        ("WS_Edible_Shroom.prefab",   "mushroom", "Mushroom", 1),
    };

    [MenuItem("Tools/Treadmill/Pickups/Make Firewood And Mushroom Collectable")]
    static void SetUpModelPickupsFromMenu()
    {
        var report = new System.Text.StringBuilder();
        foreach (var entry in ModelPickups)
        {
            string path = $"{Folder}/{entry.file}";
            string problem = MakeCollectable(path, entry.itemId, entry.displayName, entry.amount);
            report.AppendLine(problem == null
                ? $"{entry.file}: {entry.displayName} x{entry.amount}"
                : $"{entry.file}: SKIPPED - {problem}");
        }
        Debug.Log("[PickupSetup] Pickup prefabs updated:\n" + report);
        EditorUtility.DisplayDialog("Pickups set up", report.ToString(), "OK");
    }

    // Adds (or updates) the Pickup component on a model prefab's root, plus a
    // trigger box around all its meshes so the player can find it. Safe to run
    // again: an existing Pickup and trigger box are reused, not duplicated.
    // Returns null on success, or a plain-English reason it couldn't.
    public static string MakeCollectable(string prefabPath, string itemId, string displayName, int amount)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath) == null)
        {
            return "prefab not found";
        }

        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
            {
                return "it has no visible mesh to size the pickup area from";
            }

            Pickup pickup = root.GetComponent<Pickup>();
            if (pickup == null) pickup = root.AddComponent<Pickup>();
            pickup.itemId = itemId;
            pickup.displayName = displayName;
            pickup.amount = amount;

            // The box is in the root's local space, so the root's own position
            // and scale (some of these prefabs keep a scale of 3) don't matter.
            Bounds local = LocalBounds(root.transform, renderers);
            if (local.size == Vector3.zero)
            {
                return "couldn't read the size of its meshes";
            }
            BoxCollider box = FindTriggerBox(root);
            if (box == null)
            {
                box = root.AddComponent<BoxCollider>();
                box.isTrigger = true;
            }
            box.center = local.center;
            box.size = local.size;

            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            return null;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    static BoxCollider FindTriggerBox(GameObject root)
    {
        foreach (BoxCollider box in root.GetComponents<BoxCollider>())
        {
            if (box.isTrigger) return box;
        }
        return null;
    }

    static Bounds LocalBounds(Transform root, Renderer[] renderers)
    {
        bool first = true;
        Bounds result = default;
        foreach (Renderer renderer in renderers)
        {
            // Use the mesh's own bounds rather than renderer.bounds, which
            // isn't reliably up to date inside a prefab opened for editing.
            Mesh mesh = null;
            if (renderer is SkinnedMeshRenderer skinned)
            {
                mesh = skinned.sharedMesh;
            }
            else if (renderer.TryGetComponent(out MeshFilter filter))
            {
                mesh = filter.sharedMesh;
            }
            if (mesh == null) continue;

            Vector3 min = mesh.bounds.min, max = mesh.bounds.max;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = new Vector3(
                    (i & 1) == 0 ? min.x : max.x,
                    (i & 2) == 0 ? min.y : max.y,
                    (i & 4) == 0 ? min.z : max.z);
                Vector3 p = root.InverseTransformPoint(renderer.transform.TransformPoint(corner));
                if (first) { result = new Bounds(p, Vector3.zero); first = false; }
                else result.Encapsulate(p);
            }
        }
        return result;
    }

    // Saving over the same path keeps the prefab's GUID, so copies already
    // placed in scenes stay linked and pick up any changes.
    public static GameObject CreateTestPickupPrefab()
    {
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            AssetDatabase.CreateFolder("Assets", "Pickups");
        }

        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.SetColor("_BaseColor", PlaceholderColor);
            AssetDatabase.CreateAsset(material, MaterialPath);
        }

        GameObject root = new GameObject("TestPickup");
        Pickup pickup = root.AddComponent<Pickup>();
        pickup.itemId = "test_item";
        pickup.displayName = "Test Item";

        GameObject model = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        model.name = "Model";
        model.transform.SetParent(root.transform, false);
        model.transform.localPosition = new Vector3(0f, Diameter / 2f, 0f);
        model.transform.localScale = Vector3.one * Diameter;
        model.GetComponent<MeshRenderer>().sharedMaterial = material;

        // A trigger, so the player walks through items instead of bumping into them.
        model.GetComponent<SphereCollider>().isTrigger = true;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // Returns null on success, or a plain-English reason it couldn't.
    public static string AddPickupAbilityToPlayer()
    {
        GameObject player = GameObject.Find("Player_Tread");
        if (player == null)
        {
            return "There's no 'Player_Tread' in the open scene. Run Tools > Treadmill > Add Treadmill Player To Open Scene first.";
        }

        // RequireComponent brings PlayerInventory along with it.
        if (player.GetComponent<PlayerPickupInteractor>() == null)
        {
            Undo.AddComponent<PlayerPickupInteractor>(player);
        }

        Selection.activeGameObject = player;
        EditorSceneManager.MarkSceneDirty(player.scene);
        return null;
    }
}
