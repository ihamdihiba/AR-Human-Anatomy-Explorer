using System;
using UnityEngine;
using UnityEngine.EventSystems;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// The only class teammates need. Subscribe to these four events.
public class HandGestureTracker : MonoBehaviour
{
    /// Screen position in pixels, origin bottom-left (ready for Camera.ScreenPointToRay).
    public event Action<Vector2> OnIndexPoint;
    /// Movement since the last update, in screen pixels.
    public event Action<Vector2> OnTwoFingerRotate;
    public event Action OnOpenHandExplode;
    public event Action OnCloseFistReassemble;
    public event Action<HandPose> OnPoseChanged;

    [SerializeField] private GestureSettings settings = new GestureSettings();
    [SerializeField] private bool enableDebugInput = true;

    public HandPose CurrentPose => Interpreter.Pose;

    private GestureInterpreter interpreter;
    private GestureInterpreter Interpreter
    {
        get
        {
            if (interpreter == null)
            {
                interpreter = new GestureInterpreter(settings);
                interpreter.IndexPoint += RaiseIndexPoint;
                interpreter.TwoFingerRotate += RaiseRotate;
                interpreter.OpenHandExplode += RaiseExplode;
                interpreter.CloseFistReassemble += RaiseReassemble;
                interpreter.PoseChanged += pose => OnPoseChanged?.Invoke(pose);
            }
            return interpreter;
        }
    }

    private bool debugExploded, pressActive, dragging;
    private Vector2 pressStart, lastPointer;

    /// Called by the hand source with 21 landmarks in screen pixels.
    public void ProcessHand(Vector2[] landmarks) => Interpreter.Process(landmarks, Time.unscaledTime, Screen.height);

    public void ProcessNoHand() => Interpreter.NoHand(Time.unscaledTime);

    /// Member 1: call this from ResetScan().
    public void ResetGestures()
    {
        Interpreter.Reset();
        debugExploded = false;
    }

    private void RaiseIndexPoint(Vector2 position) => OnIndexPoint?.Invoke(position);
    private void RaiseRotate(Vector2 delta) => OnTwoFingerRotate?.Invoke(delta);
    private void RaiseExplode() { debugExploded = true; OnOpenHandExplode?.Invoke(); }
    private void RaiseReassemble() { debugExploded = false; OnCloseFistReassemble?.Invoke(); }

    private void Update()
    {
        if (!enableDebugInput || !(Application.isEditor || Debug.isDebugBuild)) return;

        if (SpacePressed())
        {
            if (debugExploded) RaiseReassemble();
            else RaiseExplode();
        }

        if (!ReadPointer(out Vector2 position, out bool down, out bool held, out bool up)) return;

        if (down && !(EventSystem.current != null && EventSystem.current.IsPointerOverGameObject()))
        {
            pressActive = true;
            dragging = false;
            pressStart = lastPointer = position;
        }
        if (pressActive && held)
        {
            if (!dragging && Vector2.Distance(position, pressStart) > 10f) dragging = true;
            if (dragging && position != lastPointer) RaiseRotate(position - lastPointer);
            lastPointer = position;
        }
        if (pressActive && up)
        {
            if (!dragging) RaiseIndexPoint(position);
            pressActive = false;
        }
    }

    private static bool SpacePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    private static bool ReadPointer(out Vector2 position, out bool down, out bool held, out bool up)
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = Mouse.current;
        if (mouse == null) { position = default; down = held = up = false; return false; }
        position = mouse.position.ReadValue();
        down = mouse.leftButton.wasPressedThisFrame;
        held = mouse.leftButton.isPressed;
        up = mouse.leftButton.wasReleasedThisFrame;
#else
        position = Input.mousePosition;
        down = Input.GetMouseButtonDown(0);
        held = Input.GetMouseButton(0);
        up = Input.GetMouseButtonUp(0);
#endif
        return true;
    }
}
