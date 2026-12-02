using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Editor tools for the collecting mechanic:
//   - builds the placeholder TestPickup prefab (a 0.5m sphere) to drag into
//     the scene as many times as wanted;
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
