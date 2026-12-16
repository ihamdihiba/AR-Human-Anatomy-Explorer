using UnityEngine;

/// Connects the 4 hand-gesture events to the organ scripts of Members 1 and 3.
/// Put it on the HandTracking object (it is already on the prefab). No Inspector setup is needed.
public class GestureBridge : MonoBehaviour
{
    [SerializeField] private HandGestureTracker tracker;
    [SerializeField] private OrganSpawnManager spawnManager;
    [Tooltip("Multiplies the two-finger movement before it reaches OrganManipulator")]
    [SerializeField] private float rotateSensitivity = 0.5f;
    [Tooltip("Adds Member 3's scripts to a spawned organ when its prefab does not have them")]
    [SerializeField] private bool addMissingComponents = true;

    private GameObject organ;
    private OrganManipulator manipulator;
    private OrganExplodeController exploder;
    private OrganPartSelector selector;

    private void Awake()
    {
        if (tracker == null) tracker = GetComponent<HandGestureTracker>();
        if (spawnManager == null) spawnManager = FindFirstObjectByType<OrganSpawnManager>();
        if (tracker == null) Debug.LogError("GestureBridge: no HandGestureTracker found on this object.");
        if (spawnManager == null) Debug.LogWarning("GestureBridge: no OrganSpawnManager found in the scene.");
    }

    private void OnEnable()
    {
        if (tracker != null)
        {
            tracker.OnIndexPoint += HandlePoint;
            tracker.OnTwoFingerRotate += HandleRotate;
            tracker.OnOpenHandExplode += HandleExplode;
            tracker.OnCloseFistReassemble += HandleReassemble;
        }
        OrganSpawnManager.OrganSpawned += HandleOrganSpawned;
        OrganSpawnManager.OrganCleared += HandleOrganCleared;

        if (spawnManager != null && spawnManager.ActiveOrgan != null) Bind(spawnManager.ActiveOrgan);
    }

    private void OnDisable()
    {
        if (tracker != null)
        {
            tracker.OnIndexPoint -= HandlePoint;
            tracker.OnTwoFingerRotate -= HandleRotate;
            tracker.OnOpenHandExplode -= HandleExplode;
            tracker.OnCloseFistReassemble -= HandleReassemble;
        }
        OrganSpawnManager.OrganSpawned -= HandleOrganSpawned;
        OrganSpawnManager.OrganCleared -= HandleOrganCleared;
    }

    private void HandleOrganSpawned(GameObject spawned, string organName) => Bind(spawned);

    private void HandleOrganCleared()
    {
        organ = null;
        manipulator = null;
        exploder = null;
        selector = null;
        if (tracker != null) tracker.ResetGestures();   // "New Scan" also resets the gesture state
    }

    private void Bind(GameObject go)
    {
        organ = go;
        manipulator = go.GetComponentInChildren<OrganManipulator>(true);
        exploder = go.GetComponentInChildren<OrganExplodeController>(true);
        selector = go.GetComponentInChildren<OrganPartSelector>(true);

        if (!addMissingComponents) return;
        if (selector == null) selector = go.AddComponent<OrganPartSelector>();
        if (exploder == null) exploder = go.AddComponent<OrganExplodeController>();
        if (manipulator == null) manipulator = go.AddComponent<OrganManipulator>();
    }

    // Index finger held still
    private void HandlePoint(Vector2 screenPosition)
    {
        if (organ == null)
        {
            if (spawnManager != null) spawnManager.HandleIndexPoint(screenPosition);   // only matters when Auto Spawn On Lock is off
            return;
        }
        if (exploder != null && !exploder.IsExploded) return;                          // parts can be picked only while exploded
        if (selector != null) selector.SelectPartAtScreenPoint(screenPosition);
    }

    // Two fingers moving
    private void HandleRotate(Vector2 delta)
    {
        if (manipulator == null) return;
        if (selector != null && selector.HasSelection) return;                         // not while a part is isolated
        manipulator.RotateOrgan(delta * rotateSensitivity);
    }

    // Fist, then open hand
    private void HandleExplode()
    {
        if (exploder == null) return;
        if (selector != null && selector.HasSelection) return;
        exploder.Explode();
    }

    // Open hand, then fist
    private void HandleReassemble()
    {
        if (selector != null) selector.ResetSelection();
        if (exploder != null) exploder.Reassemble();
    }
}
