using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

public static class TakProbe
{
    [MenuItem("Tools/Skyddsrum/Felsökning/Mät tak och ytterdörr")]
    public static void Probe()
    {
        var sb = new StringBuilder();
        foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var b = r.bounds;
            bool ceiling = b.max.y > 4.3f && b.size.y < 0.6f && (b.size.x > 0.8f || b.size.z > 0.8f);
            bool door = r.name.Contains("Fredsdörr") || r.name.Contains("dörr") || r.name.Contains("Dörr") || (r.transform.parent && r.transform.parent.name.Contains("Fredsdörr"));
            if (!ceiling && !door) continue;
            sb.AppendLine($"{(ceiling ? "TAK" : "DÖRR")} {P(r.transform)} act={r.gameObject.activeInHierarchy} mat={string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null"))} min={b.min:F2} max={b.max:F2} rot={r.transform.eulerAngles:F0} lpos={r.transform.localPosition:F2} lrot={r.transform.localEulerAngles:F0}");
        }
        var fd = GameObject.Find("Fredsdörr_1_ingång");
        if (fd != null)
        {
            sb.AppendLine($"FD pos={fd.transform.position:F3} rot={fd.transform.eulerAngles:F1} lrot={fd.transform.localEulerAngles:F1} scale={fd.transform.lossyScale:F2} parent={fd.transform.parent?.name}");
            foreach (Transform c in fd.GetComponentsInChildren<Transform>(true)) sb.AppendLine($"  FDc {c.name} lpos={c.localPosition:F3} lrot={c.localEulerAngles:F1} comps={string.Join(",", c.GetComponents<Component>().Select(x => x.GetType().Name))}");
            var mf = fd.GetComponentInChildren<MeshFilter>(); if (mf) sb.AppendLine($"  mesh bounds local={mf.sharedMesh.bounds.min:F3}..{mf.sharedMesh.bounds.max:F3}");
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ForrumMatning.txt"), sb.ToString());
    }
    [MenuItem("Tools/Skyddsrum/Felsökning/Titta upp i förrummet")]
    static void LookUpAnteroom() => Look(new Vector3(2.3f, 3.0f, 1.8f), Quaternion.Euler(-35f, 180f, 0f));
    [MenuItem("Tools/Skyddsrum/Felsökning/Titta upp i stora rummet")]
    static void LookUpBig() => Look(new Vector3(-1.5f, 3.0f, 0f), Quaternion.Euler(-35f, 90f, 0f));
    [MenuItem("Tools/Skyddsrum/Felsökning/Titta på ytterdörren")]
    static void LookDoor()
    {
        var sv = SceneView.lastActiveSceneView; if (sv == null) return;
        sv.drawGizmos = false; sv.orthographic = false;
        sv.LookAt(new Vector3(3.1f, 3.1f, 2.95f), Quaternion.Euler(8f, 0f, 0f), 1.4f);
        sv.Repaint();
    }
    static void Look(Vector3 p, Quaternion r)
    {
        var sv = SceneView.lastActiveSceneView; if (sv == null) return;
        sv.drawGizmos = false; sv.orthographic = false;
        sv.LookAt(p + r * Vector3.forward * 0.6f, r, 0.6f);
        sv.Repaint();
    }

    [MenuItem("Tools/Skyddsrum/Felsökning/Vad finns ovanför?")]
    static void WhatsAbove()
    {
        var sb = new StringBuilder();
        var pts = new (string, Vector3)[] { ("Förrum mitt", new Vector3(2.3f, 3f, 1.8f)), ("Förrum vid ytterdörr", new Vector3(3.2f, 3f, 2.6f)),
            ("Förrum väst", new Vector3(1.2f, 3f, 1.5f)), ("Toalett", new Vector3(2.3f, 3f, -1.2f)), ("Stora rummet", new Vector3(-1.5f, 3f, 0f)) };
        foreach (var (n, p) in pts)
        {
            sb.AppendLine($"== {n} {p}");
            foreach (var h in Physics.RaycastAll(p, Vector3.up, 5f, ~0, QueryTriggerInteraction.Collide).OrderBy(h => h.distance))
            {
                var r = h.collider.GetComponent<Renderer>();
                sb.AppendLine($"   hit {P(h.collider.transform)} y={h.point.y:F2} mat={(r ? string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null")) : "-")} trig={h.collider.isTrigger}");
            }
            // även renderare utan kollision ovanför punkten
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var b = r.bounds;
                if (b.min.y > p.y && b.min.x < p.x && b.max.x > p.x && b.min.z < p.z && b.max.z > p.z && b.size.x > 0.5f && b.size.z > 0.5f)
                    sb.AppendLine($"   rend {P(r.transform)} ymin={b.min.y:F2} ymax={b.max.y:F2} mat={string.Join(",", r.sharedMaterials.Select(m => m ? m.name : "null"))} col={(r.GetComponent<Collider>() != null)}");
            }
        }
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ForrumMatning.txt"), sb.ToString());
    }

    [MenuItem("Tools/Skyddsrum/Felsökning/Titta upp (under Play)")]
    static void TiltUp() => Tilt(-45f);
    [MenuItem("Tools/Skyddsrum/Felsökning/Titta rakt fram (under Play)")]
    static void TiltLevel() => Tilt(0f);
    static void Tilt(float pitch)
    {
        if (!EditorApplication.isPlaying) return;
        var cam = Camera.main; if (cam == null || cam.transform.parent == null) return;
        var off = cam.transform.parent;
        var e = off.localEulerAngles; off.localEulerAngles = new Vector3(pitch, e.y, e.z);
    }

    [MenuItem("Tools/Skyddsrum/Felsökning/Ytterdörrens form")]
    static void DoorShape()
    {
        var d = GameObject.Find("Fredsdörr_1_ingång"); if (d == null) return;
        var t = d.transform; var m = d.GetComponent<MeshFilter>().sharedMesh;
        var pts = m.vertices.Select(v => t.TransformPoint(v)).Select(v => $"({v.x:F2},{v.z:F2})").Distinct().OrderBy(x => x);
        var sb = new StringBuilder($"verts={m.vertexCount} sub={m.subMeshCount}\n");
        sb.AppendLine(string.Join(" ", pts));
        var ys = m.vertices.Select(v => t.TransformPoint(v).y).Select(y => System.Math.Round(y, 2)).Distinct().OrderBy(y => y);
        sb.AppendLine("y: " + string.Join(" ", ys));
        System.IO.File.WriteAllText(System.IO.Path.Combine(Application.dataPath, "..", "ForrumMatning.txt"), sb.ToString());
    }

    static string P(Transform t) { var s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }
}
