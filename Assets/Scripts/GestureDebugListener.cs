using UnityEngine;

/// Put in TestScene. Prints every event and rotates an optional test object.
public class GestureDebugListener : MonoBehaviour
{
    [SerializeField] private HandGestureTracker tracker;
    [SerializeField] private Transform testObject;
    [SerializeField] private float rotateSpeed = 0.25f;

    private string lastEvent = "none";

    private void OnEnable()
    {
        tracker.OnIndexPoint += Point;
        tracker.OnTwoFingerRotate += Rotate;
        tracker.OnOpenHandExplode += Explode;
        tracker.OnCloseFistReassemble += Reassemble;
    }

    private void OnDisable()
    {
        tracker.OnIndexPoint -= Point;
        tracker.OnTwoFingerRotate -= Rotate;
        tracker.OnOpenHandExplode -= Explode;
        tracker.OnCloseFistReassemble -= Reassemble;
    }

    private void Point(Vector2 p) => Log($"IndexPoint {p}");
    private void Explode() => Log("Explode");
    private void Reassemble() => Log("Reassemble");

    private void Rotate(Vector2 d)
    {
        if (testObject != null)
            testObject.Rotate(new Vector3(d.y, -d.x, 0f) * rotateSpeed, Space.World);
        lastEvent = $"Rotate {d}";
    }

    private void Log(string message)
    {
        lastEvent = message;
        Debug.Log(message);
    }

    private void OnGUI()
    {
        GUI.skin.label.fontSize = Screen.height / 35;
        GUI.Label(new Rect(20, 60, Screen.width - 40, Screen.height / 6),
            $"Pose: {tracker.CurrentPose}\nLast: {lastEvent}");
    }
}
