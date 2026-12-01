using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Teleportation;

/// <summary>
/// Teleportpunkter: diskreta ringar på golvet. De är osynliga tills spelaren gör teleportgesten
/// (teleportstrålen är aktiv). Då tonar de fram, och den man pekar på lyser upp.
/// </summary>
public class TeleportPoints : MonoBehaviour
{
    public Color color = new Color(0.55f, 0.85f, 1f);
    [Range(0f, 1f)] public float hiddenAlpha = 0f;
    [Range(0f, 1f)] public float shownAlpha = 0.5f;
    [Range(0f, 1f)] public float hoverAlpha = 0.95f;
    public float fadeSpeed = 4f;
    [Tooltip("Interaktionslagret som teleportstrålen använder")]
    public int teleportLayerMask = 1 << 31;

    /// <summary>Endast test: visa ringarna hela tiden.</summary>
    [System.NonSerialized] public bool debugAlwaysShow;

    TeleportationAnchor[] _anchors;
    Renderer[] _rings;
    float[] _alpha;
    XRRayInteractor[] _rays = new XRRayInteractor[0];
    float _nextScan;
    MaterialPropertyBlock _mpb;

    void Start()
    {
        _anchors = GetComponentsInChildren<TeleportationAnchor>(true);
        _rings = new Renderer[_anchors.Length];
        _alpha = new float[_anchors.Length];
        for (int i = 0; i < _anchors.Length; i++)
        {
            var r = _anchors[i].transform.Find("Ring");
            _rings[i] = r != null ? r.GetComponent<Renderer>() : null;
            _alpha[i] = hiddenAlpha;
            Apply(i, 1f);
        }
    }

    void Update()
    {
        bool teleporting = debugAlwaysShow || TeleportRayActive();
        for (int i = 0; i < _anchors.Length; i++)
        {
            var a = _anchors[i];
            if (a == null || !a.gameObject.activeInHierarchy) continue;
            bool hover = teleporting && a.isHovered;
            float target = !teleporting ? hiddenAlpha : hover ? hoverAlpha : shownAlpha;
            _alpha[i] = Mathf.MoveTowards(_alpha[i], target, fadeSpeed * Time.deltaTime);
            float scale = hover ? 1f + 0.06f * Mathf.Sin(Time.time * 8f) + 0.08f : 1f;
            Apply(i, scale);
        }
    }

    void Apply(int i, float scale)
    {
        var r = _rings[i];
        if (r == null) return;
        bool visible = _alpha[i] > 0.01f;
        if (r.enabled != visible) r.enabled = visible;
        if (!visible) return;
        if (_mpb == null) _mpb = new MaterialPropertyBlock();
        var c = color; c.a = _alpha[i];
        _mpb.SetColor("_BaseColor", c);
        r.SetPropertyBlock(_mpb);
        r.transform.localScale = new Vector3(scale, 1f, scale);
    }

    bool TeleportRayActive()
    {
        if (Time.time >= _nextScan)
        {
            _nextScan = Time.time + 1f;
            _rays = FindObjectsByType<XRRayInteractor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        }
        foreach (var ray in _rays)
            if (ray != null && ray.isActiveAndEnabled && (ray.interactionLayers.value & teleportLayerMask) != 0)
                return true;
        return false;
    }
}
