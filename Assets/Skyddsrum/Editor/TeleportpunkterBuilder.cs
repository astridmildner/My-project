using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Meny: Tools > Skyddsrum > Teleportpunkter > Bygg / Ta bort
/// 8 neutrala teleportpunkter utspridda i rummen. Skyddsrummets punkter aktiveras när dörren öppnas.
/// </summary>
public static class TeleportpunkterBuilder
{
    const string GroupName = "Teleportpunkter";
    const float FloorY = 2.10f;
    const string MatPath = "Assets/Skyddsrum/Material/Teleportring.mat";
    const string MeshPath = "Assets/Skyddsrum/Modeller/Teleportring.asset";

    struct Room { public string name; public Rect xz; public bool shelter; }
    static readonly Room Forrum = new Room { name = "Förrummet", xz = Rect.MinMaxRect(0.8f, 0.95f, 3.85f, 2.75f), shelter = false };
    static readonly Room Stora = new Room { name = "Stora rummet", xz = Rect.MinMaxRect(-3.75f, -2.8f, 0.4f, 2.75f), shelter = true };
    static readonly Room Toalett = new Room { name = "Toalettrummet", xz = Rect.MinMaxRect(0.8f, -2.8f, 3.85f, 0.55f), shelter = true };

    static readonly (Room room, Vector2 xz)[] Candidates =
    {
        (Forrum, new Vector2(3.15f, 2.30f)),
        (Forrum, new Vector2(1.45f, 1.85f)),
        (Stora, new Vector2(-3.0f, -1.9f)),
        (Stora, new Vector2(-3.0f, 1.9f)),
        (Stora, new Vector2(-1.4f, 0.0f)),
        (Stora, new Vector2(-0.3f, -1.9f)),
        (Stora, new Vector2(-0.3f, 1.9f)),
        (Toalett, new Vector2(1.7f, -0.2f)),
    };

    [MenuItem("Tools/Skyddsrum/Teleportpunkter/Bygg teleportpunkter")]
    public static void Build()
    {
        if (EditorApplication.isPlaying) { Log("[Teleportpunkter] Stoppa Play först."); return; }
        Remove(false);
        var door = Object.FindFirstObjectByType<ShelterDoor>(FindObjectsInactive.Include);

        var root = new GameObject(GroupName);
        Undo.RegisterCreatedObjectUndo(root, "Teleportpunkter");
        var points = root.AddComponent<TeleportPoints>();
        int layer = InteractionLayerMask.GetMask("Teleport");
        if (layer == 0) layer = 1 << 31;
        points.teleportLayerMask = layer;

        var inForrum = new GameObject("Förrummet").transform; inForrum.SetParent(root.transform, false);
        var inShelter = new GameObject("Skyddsrummet (öppnas med dörren)").transform; inShelter.SetParent(root.transform, false);

        var mesh = RingMesh();
        var mat = RingMaterial();
        var log = new List<string>();
        int n = 0;
        foreach (var (room, wanted) in Candidates)
        {
            if (!FindFreeSpot(room, wanted, out var spot)) { log.Add($"{room.name} {wanted}: ingen plats"); continue; }
            n++;
            var go = new GameObject($"Teleportpunkt {n} – {room.name}");
            go.transform.SetParent(room.shelter ? inShelter : inForrum, false);
            go.transform.position = new Vector3(spot.x, FloorY, spot.y);

            var col = go.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.007f, 0f);
            col.size = new Vector3(1.0f, 0.014f, 1.0f); // stor träffyta – man behöver inte sikta exakt

            var anchor = go.AddComponent<TeleportationAnchor>();
            anchor.interactionLayers = layer;
            anchor.matchOrientation = MatchOrientation.None;
            anchor.teleportAnchorTransform = go.transform;

            var ring = new GameObject("Ring");
            ring.transform.SetParent(go.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.018f, 0f);
            ring.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = ring.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.enabled = false;

            if (Vector2.Distance(spot, wanted) > 0.01f) log.Add($"{n} flyttad {wanted}→({spot.x:F2},{spot.y:F2})");
        }

        // Skyddsrummets punkter tänds först när dörren öppnas (som teleportytorna)
        if (door != null)
        {
            Undo.RecordObject(door, "Teleportpunkter vid dörren");
            var list = door.enableWhenOpen.Where(g => g != null && g.name != inShelter.name).ToList();
            list.Add(inShelter.gameObject);
            door.enableWhenOpen = list.ToArray();
            EditorUtility.SetDirty(door);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(root.scene);
        EditorSceneManager.SaveOpenScenes();
        Selection.activeGameObject = root;
        Log($"[Teleportpunkter] {n} punkter byggda. {string.Join("; ", log)} (scenen sparad)");
    }

    [MenuItem("Tools/Skyddsrum/Teleportpunkter/Ta bort teleportpunkter")]
    public static void RemoveMenu() => Remove(true);

    static void Remove(bool save)
    {
        if (EditorApplication.isPlaying) return;
        var old = GameObject.Find(GroupName);
        var door = Object.FindFirstObjectByType<ShelterDoor>(FindObjectsInactive.Include);
        if (door != null)
        {
            Undo.RecordObject(door, "Ta bort teleportpunkter");
            door.enableWhenOpen = door.enableWhenOpen.Where(g => g != null && !g.name.StartsWith("Skyddsrummet (öppnas")).ToArray();
            EditorUtility.SetDirty(door);
        }
        // även en inaktiv grupp
        foreach (var t in Object.FindObjectsByType<TeleportPoints>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            Undo.DestroyObjectImmediate(t.gameObject);
        if (old != null) Undo.DestroyObjectImmediate(old);
        if (save)
        {
            EditorSceneManager.MarkSceneDirty(UnityEngine.SceneManagement.SceneManager.GetActiveScene());
            EditorSceneManager.SaveOpenScenes();
            Log("[Teleportpunkter] Borttagna. (scenen sparad)");
        }
    }

    /// <summary>Hittar en ledig plats nära önskad punkt: inga möbler/väggar inom ~0.3 m och golv under.</summary>
    static bool FindFreeSpot(Room room, Vector2 wanted, out Vector2 spot)
    {
        foreach (float rad in new[] { 0f, 0.25f, 0.5f, 0.75f, 1.0f, 1.25f })
        {
            int steps = rad == 0f ? 1 : 12;
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                var p = wanted + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rad;
                if (!room.xz.Contains(p)) continue;
                if (IsFree(p)) { spot = p; return true; }
            }
        }
        spot = wanted;
        return false;
    }

    static bool IsFree(Vector2 p)
    {
        var center = new Vector3(p.x, FloorY + 0.95f, p.y);
        var hits = Physics.OverlapBox(center, new Vector3(0.35f, 0.75f, 0.35f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits)
        {
            if (h.GetComponentInParent<Unity.XR.CoreUtils.XROrigin>() != null) continue; // spelaren
            if (h.GetComponentInParent<XRGrabInteractable>() != null) continue;           // lösa saker
            return false;
        }
        // golv under?
        return Physics.Raycast(new Vector3(p.x, FloorY + 0.5f, p.y), Vector3.down, out var hit, 1f, ~0, QueryTriggerInteraction.Ignore)
               && Mathf.Abs(hit.point.y - FloorY) < 0.06f;
    }

    static Mesh RingMesh()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(MeshPath);
        var m = new Mesh { name = "Teleportring" };
        var v = new List<Vector3>(); var tri = new List<int>();
        const int seg = 48;
        const float ro = 0.36f, ri = 0.31f, dot = 0.045f;
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            v.Add(d * ri); v.Add(d * ro);
            if (i > 0) { int b = v.Count - 4; tri.AddRange(new[] { b, b + 1, b + 3, b, b + 3, b + 2 }); }
        }
        int c = v.Count; v.Add(Vector3.zero);
        for (int i = 0; i <= seg; i++)
        {
            float a = i * Mathf.PI * 2f / seg;
            v.Add(new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dot);
            if (i > 0) tri.AddRange(new[] { c, c + i + 1, c + i });
        }
        m.SetVertices(v); m.SetTriangles(tri, 0);
        m.RecalculateNormals(); m.RecalculateBounds();
        if (existing != null) { EditorUtility.CopySerialized(m, existing); return existing; }
        AssetDatabase.CreateAsset(m, MeshPath);
        return m;
    }

    static Material RingMaterial()
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
        var sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, MatPath); }
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = (int)RenderQueue.Transparent;
        m.SetColor("_BaseColor", new Color(0.55f, 0.85f, 1f, 0.5f));
        EditorUtility.SetDirty(m);
        return m;
    }

    [MenuItem("Tools/Skyddsrum/Teleportpunkter/Test under Play: visa ringarna")]
    static void TestShow()
    {
        if (!EditorApplication.isPlaying) { Log("[Teleportpunkter] Tryck Play först."); return; }
        foreach (var d in Object.FindObjectsByType<ShelterDoor>(FindObjectsSortMode.None))
            foreach (var g in d.enableWhenOpen) if (g != null) g.SetActive(true);
        foreach (var t in Object.FindObjectsByType<TeleportPoints>(FindObjectsSortMode.None)) t.debugAlwaysShow = !t.debugAlwaysShow;
    }

    static void Log(string msg)
    {
        Debug.Log(msg);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ForrumMatning.txt"), msg);
    }
}
