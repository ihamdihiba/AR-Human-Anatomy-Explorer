using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public class OrganSpawnManager : MonoBehaviour
{
    [Serializable]
    public class OrganEntry
    {
        public string imageName;   // must match the name in the ReferenceImageLibrary
        public GameObject prefab;  // prefab from Assets/Prefabs/Organs
    }

    [SerializeField] private ARTrackedImageManager imageManager;
    [SerializeField] private List<OrganEntry> organs = new List<OrganEntry>();

    [Header("Behaviour")]
    [Tooltip("ON: organ spawns as soon as the marker is locked. OFF: waits for HandleIndexPoint().")]
    [SerializeField] private bool autoSpawnOnLock = true;
    [SerializeField] private float targetSizeMeters = 0.25f;
    [SerializeField] private float heightAboveMarker = 0.12f;
    [SerializeField] private float positionSmoothSpeed = 10f;

    [Header("Optional marker highlight (a Quad prefab with a transparent material)")]
    [SerializeField] private GameObject highlightPrefab;

    [Header("Editor testing")]
    [SerializeField] private string debugOrganName = "heart";

    public static event Action<GameObject, string> OrganSpawned;
    public static event Action OrganCleared;

    public GameObject ActiveOrgan { get; private set; }
    public string ActiveOrganName { get; private set; }

    private readonly Dictionary<string, GameObject> prefabLookup = new Dictionary<string, GameObject>();
    private ARTrackedImage candidateImage;
    private ARTrackedImage anchorImage;
    private GameObject highlightInstance;

    private void Awake()
    {
        foreach (var o in organs)
            if (o.prefab != null && !string.IsNullOrEmpty(o.imageName))
                prefabLookup[o.imageName] = o.prefab;
    }

    private void OnEnable()  { imageManager.trackablesChanged.AddListener(OnTrackablesChanged); }
    private void OnDisable() { imageManager.trackablesChanged.RemoveListener(OnTrackablesChanged); }

    private void OnTrackablesChanged(ARTrackablesChangedEventArgs<ARTrackedImage> args)
    {
        foreach (var img in args.added)   Process(img);
        foreach (var img in args.updated) Process(img);
    }

    private void Process(ARTrackedImage img)
    {
        if (img.trackingState != TrackingState.Tracking) return;
        string name = img.referenceImage.name;
        if (string.IsNullOrEmpty(name) || !prefabLookup.ContainsKey(name)) return;

        if (ActiveOrgan == null)
        {
            if (candidateImage != img)
            {
                candidateImage = img;
                ShowHighlight(img);
            }
            if (autoSpawnOnLock) SpawnForCandidate();
        }
        else if (img == anchorImage)
        {
            Vector3 targetPos = img.transform.position + img.transform.up * heightAboveMarker;
            ActiveOrgan.transform.position = Vector3.Lerp(
                ActiveOrgan.transform.position,
                targetPos,
                Time.deltaTime * positionSmoothSpeed
            );
        }
    }

    public void HandleIndexPoint(Vector2 screenPos)
    {
        if (ActiveOrgan == null && candidateImage != null) SpawnForCandidate();
    }

    private void SpawnForCandidate()
    {
        if (candidateImage == null) return;
        string name = candidateImage.referenceImage.name;
        Vector3 pos = candidateImage.transform.position + candidateImage.transform.up * heightAboveMarker;
        Quaternion rot = Quaternion.Euler(0f, candidateImage.transform.eulerAngles.y, 0f);
        anchorImage = candidateImage;
        Spawn(name, pos, rot);
    }

    private void Spawn(string name, Vector3 pos, Quaternion rot)
    {
        if (!prefabLookup.TryGetValue(name, out var prefab)) { Debug.LogWarning($"No prefab for '{name}'"); return; }

        ActiveOrgan = Instantiate(prefab, pos, rot);
        ActiveOrganName = name;
        FitToSize(ActiveOrgan, targetSizeMeters);

        if (ActiveOrgan.GetComponentInChildren<OrganPartSelector>(true) == null)
        {
            ActiveOrgan.AddComponent<OrganPartSelector>();
        }

        OrganSpawned?.Invoke(ActiveOrgan, name);
    }

    private void FitToSize(GameObject go, float target)
    {
        var renderers = go.GetComponentsInChildren<MeshRenderer>();
        if (renderers.Length == 0) return;
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers) b.Encapsulate(r.bounds);
        float largest = Mathf.Max(b.size.x, b.size.y, b.size.z);
        if (largest > 0.0001f) go.transform.localScale *= target / largest;
    }

    private void ShowHighlight(ARTrackedImage img)
    {
        if (highlightPrefab == null) return;
        if (highlightInstance != null) Destroy(highlightInstance);
        highlightInstance = Instantiate(highlightPrefab, img.transform);
        highlightInstance.transform.localPosition = new Vector3(0, 0.001f, 0);
        highlightInstance.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        highlightInstance.transform.localScale = new Vector3(img.size.x, img.size.y, 1f);
    }

    public void ResetScan()
    {
        if (ActiveOrgan != null) Destroy(ActiveOrgan);
        if (highlightInstance != null) Destroy(highlightInstance);
        ActiveOrgan = null;
        ActiveOrganName = null;
        candidateImage = null;
        anchorImage = null;
        OrganCleared?.Invoke();
    }

    [ContextMenu("Debug Spawn")]
    private void DebugSpawn()
    {
        if (ActiveOrgan != null) ResetScan();
        var cam = Camera.main;
        Vector3 pos = cam != null ? cam.transform.position + cam.transform.forward * 0.5f : Vector3.zero;
        Spawn(debugOrganName, pos, Quaternion.identity);
    }
}