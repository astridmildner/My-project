using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Meny: Tools > Skyddsrum > Ytterdörren > Stäng / Öppna (som innan)
/// Ytterdörren till förrummet (Fredsdörr_1_ingång) är modellerad öppen. Den här vrids runt sitt
/// gångjärn tills den ligger i väggen, så att man inte ser ut.
/// </summary>
public static class YtterdorrBuilder
{
    const string DoorName = "Fredsdörr_1_ingång";
    const string PrefKey = "Skyddsrum_Ytterdorr_Original";
    const float WallZ = 2.98f; // mitten av ytterväggen (z 2.83–3.13)

    [MenuItem("Tools/Skyddsrum/Ytterdörren/Stäng ytterdörren")]
    public static void Close()
    {
        if (EditorApplication.isPlaying) { Log("[Ytterdörr] Stoppa Play först."); return; }
        var door = GameObject.Find(DoorName);
        if (door == null) { Log("[Ytterdörr] Hittade inte " + DoorName); return; }
        var t = door.transform;
        var mf = door.GetComponent<MeshFilter>();
        var verts = mf.sharedMesh.vertices.Select(v => t.TransformPoint(v)).ToArray();

        // Gångjärnet = änden närmast väggen, fria änden = längst ut
        float minZ = verts.Min(v => v.z), maxZ = verts.Max(v => v.z);
        var nearWall = verts.Where(v => v.z < minZ + 0.12f).ToArray();
        var farEnd = verts.Where(v => v.z > maxZ - 0.12f).ToArray();
        Vector3 hinge = new Vector3(nearWall.Average(v => v.x), 0f, nearWall.Average(v => v.z));
        Vector3 far = new Vector3(farEnd.Average(v => v.x), 0f, farEnd.Average(v => v.z));
        if (maxZ - minZ < 0.3f) { FitHeight(door); Log("[Ytterdörr] Dörren var redan stängd – höjden anpassad till öppningen."); return; }

        // Stängd: dörrbladet ska peka längs väggen (x) åt det håll den fria änden ligger
        Vector3 open = far - hinge;
        Vector3 closed = new Vector3(Mathf.Sign(open.x), 0f, 0f);
        float angle = Vector3.SignedAngle(new Vector3(open.x, 0f, open.z), closed, Vector3.up);

        if (!EditorPrefs.HasKey(PrefKey))
            EditorPrefs.SetString(PrefKey, JsonUtility.ToJson(new Saved { pos = t.position, rot = t.rotation, scale = t.localScale }));
        Undo.RecordObject(t, "Stäng ytterdörren");
        t.RotateAround(new Vector3(hinge.x, t.position.y, hinge.z), Vector3.up, angle);

        // Lägg dörren mitt i väggen
        var w = mf.sharedMesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
        t.position += new Vector3(0f, 0f, WallZ - (w.Min(v => v.z) + w.Max(v => v.z)) / 2f);
        FitHeight(door);
        w = mf.sharedMesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
        var b = new Bounds(w[0], Vector3.zero); foreach (var v in w) b.Encapsulate(v);
        EditorSceneManager.MarkSceneDirty(door.scene);
        EditorSceneManager.SaveOpenScenes();
        Log($"[Ytterdörr] Stängd: vred {angle:F0}° runt gångjärnet vid x={hinge.x:F2}. Nu x {b.min.x:F2}–{b.max.x:F2}, z {b.min.z:F2}–{b.max.z:F2}. (scenen sparad)");
    }

    [MenuItem("Tools/Skyddsrum/Ytterdörren/Öppna ytterdörren (som innan)")]
    public static void Open()
    {
        if (EditorApplication.isPlaying) { Log("[Ytterdörr] Stoppa Play först."); return; }
        var door = GameObject.Find(DoorName);
        if (door == null || !EditorPrefs.HasKey(PrefKey)) { Log("[Ytterdörr] Inget sparat läge att återställa."); return; }
        var s = JsonUtility.FromJson<Saved>(EditorPrefs.GetString(PrefKey));
        Undo.RecordObject(door.transform, "Öppna ytterdörren");
        door.transform.SetPositionAndRotation(s.pos, s.rot);
        if (s.scale != Vector3.zero) door.transform.localScale = s.scale;
        EditorPrefs.DeleteKey(PrefKey);
        EditorSceneManager.MarkSceneDirty(door.scene);
        EditorSceneManager.SaveOpenScenes();
        Log("[Ytterdörr] Återställd till öppen. (scenen sparad)");
    }

    [System.Serializable] class Saved { public Vector3 pos; public Quaternion rot; public Vector3 scale; }

    const float OpeningTop = 4.20f; // underkant på bjälken över ytterdörren

    /// <summary>Sträcker dörren lodrätt så att den når upp till bjälken (ingen glipa ovanför).</summary>
    static void FitHeight(GameObject door)
    {
        var t = door.transform;
        var mesh = door.GetComponent<MeshFilter>().sharedMesh;
        var w = mesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
        float bottom = w.Min(v => v.y), top = w.Max(v => v.y);
        if (top >= OpeningTop - 0.005f || top - bottom < 0.5f) return;
        if (!EditorPrefs.HasKey(PrefKey))
            EditorPrefs.SetString(PrefKey, JsonUtility.ToJson(new Saved { pos = t.position, rot = t.rotation, scale = t.localScale }));
        Undo.RecordObject(t, "Anpassa ytterdörrens höjd");
        float k = (OpeningTop - bottom) / (top - bottom);
        // Vilken lokal axel pekar uppåt?
        Vector3 up = t.InverseTransformDirection(Vector3.up);
        Vector3 a = new Vector3(Mathf.Abs(up.x), Mathf.Abs(up.y), Mathf.Abs(up.z));
        Vector3 s = t.localScale;
        if (a.x >= a.y && a.x >= a.z) s.x *= k; else if (a.y >= a.z) s.y *= k; else s.z *= k;
        t.localScale = s;
        // Behåll underkanten på golvet
        w = mesh.vertices.Select(v => t.TransformPoint(v)).ToArray();
        t.position += new Vector3(0f, bottom - w.Min(v => v.y), 0f);
        EditorUtility.SetDirty(t);
        EditorSceneManager.MarkSceneDirty(door.scene);
        EditorSceneManager.SaveOpenScenes();
    }

    static void Log(string msg)
    {
        Debug.Log(msg);
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ForrumMatning.txt"), msg);
    }
}
