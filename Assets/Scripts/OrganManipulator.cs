using UnityEngine;
using UnityEngine.InputSystem;

public class OrganManipulator : MonoBehaviour
{
    [Header("Rotation Settings")]
    [SerializeField] private float rotationSpeed = 0.4f;
    [SerializeField] private float smoothDamping = 12f;
    [SerializeField] private bool invertVertical = true;

    [Header("Editor / Desktop Testing")]
    [SerializeField] private bool enableMouseDragTest = true;

    private Vector2 currentVelocity;
    private Vector2 lastMousePos;
    private bool isDraggingMouse;

    private void Update()
    {
        if (enableMouseDragTest)
        {
            HandleMouseTest();
        }

        if (currentVelocity.sqrMagnitude > 0.0001f)
        {
            ApplyRotation(currentVelocity * Time.deltaTime);
            currentVelocity = Vector2.Lerp(currentVelocity, Vector2.zero, Time.deltaTime * smoothDamping);
        }
    }

    public void RotateOrgan(Vector2 delta)
    {
        currentVelocity = delta * rotationSpeed * 60f;
    }

    public void ResetRotation()
    {
        currentVelocity = Vector2.zero;
        transform.localRotation = Quaternion.identity;
    }

    private void ApplyRotation(Vector2 angularDelta)
    {
        Camera cam = Camera.main;
        Vector3 rightAxis = cam != null ? cam.transform.right : Vector3.right;
        float verticalSign = invertVertical ? 1f : -1f;

        transform.Rotate(Vector3.up, -angularDelta.x, Space.World);
        transform.Rotate(rightAxis, angularDelta.y * verticalSign, Space.World);
    }

    private void HandleMouseTest()
    {
        if (Mouse.current == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            isDraggingMouse = true;
            lastMousePos = Mouse.current.position.ReadValue();
        }
        else if (Mouse.current.leftButton.isPressed && isDraggingMouse)
        {
            Vector2 currentMousePos = Mouse.current.position.ReadValue();
            Vector2 delta = currentMousePos - lastMousePos;
            lastMousePos = currentMousePos;

            if (delta.sqrMagnitude > 0.01f)
            {
                RotateOrgan(delta);
            }
        }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            isDraggingMouse = false;
        }
    }
}