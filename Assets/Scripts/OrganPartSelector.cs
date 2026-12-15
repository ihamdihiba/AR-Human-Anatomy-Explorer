using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class OrganPartSelector : MonoBehaviour
{
    [Header("Isolation Layout (Viewport Coordinates)")]
    [SerializeField] private Vector3 focusViewportPos = new Vector3(0.72f, 0.48f, 0.45f);
    [SerializeField] private float focusScaleMultiplier = 1.25f;

    [Header("Minimized Top Bar Layout")]
    [SerializeField] private float topBarViewportY = 0.86f;
    [SerializeField] private float topBarSpacing = 0.11f;
    [SerializeField] private float uniformThumbnailSize = 0.045f;

    [Header("Animation & Testing")]
    [SerializeField] private float transitionSpeed = 7f;
    [SerializeField] private float clickAssistRadius = 0.02f;
    [SerializeField] private bool enableClickTest = true;

    public static event Action<string> PartSelected;
    public static event Action SelectionCleared;

    private class PartState
    {
        public Transform partTransform;
        public Vector3 restingLocalPos;
        public Quaternion restingLocalRot;
        public Vector3 restingLocalScale;
    }

    private readonly List<PartState> parts = new List<PartState>();
    private Transform selectedPart;

    public bool HasSelection => selectedPart != null;
    public string SelectedPartName => selectedPart != null ? selectedPart.name : string.Empty;

    private void Awake()
    {
        InitializeParts();
    }

    private void InitializeParts()
    {
        parts.Clear();
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);

        foreach (var r in renderers)
        {
            if (r.transform == transform) continue;
            if (parts.Exists(p => p.partTransform == r.transform)) continue;

            if (r.GetComponent<Collider>() == null)
            {
                MeshCollider mc = r.gameObject.AddComponent<MeshCollider>();
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    mc.sharedMesh = mf.sharedMesh;
                }
            }

            parts.Add(new PartState
            {
                partTransform = r.transform,
                restingLocalPos = r.transform.localPosition,
                restingLocalRot = r.transform.localRotation,
                restingLocalScale = r.transform.localScale
            });
        }
    }

    private void Update()
    {
        if (enableClickTest)
        {
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
            {
                SelectPartAtScreenPoint(Mouse.current.position.ReadValue());
            }
            else if ((Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) ||
                     (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame))
            {
                ResetSelection();
            }
        }

        if (selectedPart != null)
        {
            UpdateIsolatedLayout();
        }
    }

    public bool SelectPartAtScreenPoint(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null) return false;

        Ray ray = cam.ScreenPointToRay(screenPos);
        bool didHit = Physics.Raycast(ray, out RaycastHit hit, 20f);

        if (!didHit && clickAssistRadius > 0f)
        {
            didHit = Physics.SphereCast(ray, clickAssistRadius, out hit, 20f);
        }

        if (didHit)
        {
            PartState matched = parts.Find(p => hit.transform == p.partTransform || hit.transform.IsChildOf(p.partTransform));
            if (matched != null)
            {
                if (selectedPart == null)
                {
                    foreach (var p in parts)
                    {
                        p.restingLocalPos = p.partTransform.localPosition;
                        p.restingLocalRot = p.partTransform.localRotation;
                    }
                }

                selectedPart = matched.partTransform;
                PartSelected?.Invoke(selectedPart.name);
                return true;
            }
        }

        return false;
    }

    public void ResetSelection()
    {
        if (selectedPart == null) return;

        selectedPart = null;
        foreach (var p in parts)
        {
            if (p.partTransform == null) continue;
            p.partTransform.localPosition = p.restingLocalPos;
            p.partTransform.localRotation = p.restingLocalRot;
            p.partTransform.localScale = p.restingLocalScale;
        }

        SelectionCleared?.Invoke();
    }

    private void UpdateIsolatedLayout()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        float distToOrgan = Vector3.Distance(cam.transform.position, transform.position);
        float targetDepth = Mathf.Clamp(distToOrgan, 0.35f, 1.5f);

        Vector3 focusWorldPos = cam.ViewportToWorldPoint(new Vector3(focusViewportPos.x, focusViewportPos.y, targetDepth));
        PartState selectedState = parts.Find(p => p.partTransform == selectedPart);

        if (selectedState != null)
        {
            selectedPart.localScale = Vector3.Lerp(
                selectedPart.localScale,
                selectedState.restingLocalScale * focusScaleMultiplier,
                Time.deltaTime * transitionSpeed
            );

            Vector3 pivotOffset = GetVisualBoundsOffset(selectedPart);
            selectedPart.position = Vector3.Lerp(selectedPart.position, focusWorldPos - pivotOffset, Time.deltaTime * transitionSpeed);
        }

        List<PartState> others = parts.FindAll(p => p.partTransform != selectedPart);
        float totalWidth = (others.Count - 1) * topBarSpacing;
        float startX = 0.5f - (totalWidth * 0.5f);
        float targetMeters = uniformThumbnailSize * targetDepth;

        for (int i = 0; i < others.Count; i++)
        {
            PartState other = others[i];
            if (other.partTransform == null) continue;

            float vx = Mathf.Clamp(startX + (i * topBarSpacing), 0.12f, 0.88f);
            Vector3 slotWorldPos = cam.ViewportToWorldPoint(new Vector3(vx, topBarViewportY, targetDepth));

            Renderer r = other.partTransform.GetComponentInChildren<Renderer>();
            if (r != null)
            {
                float currentMaxDim = Mathf.Max(r.bounds.size.x, r.bounds.size.y, r.bounds.size.z);
                if (currentMaxDim > 0.0001f)
                {
                    float scaleRatio = targetMeters / currentMaxDim;
                    Vector3 targetScale = other.partTransform.localScale * scaleRatio;
                    other.partTransform.localScale = Vector3.Lerp(other.partTransform.localScale, targetScale, Time.deltaTime * transitionSpeed);
                }
            }

            Vector3 pivotOffset = GetVisualBoundsOffset(other.partTransform);
            other.partTransform.position = Vector3.Lerp(other.partTransform.position, slotWorldPos - pivotOffset, Time.deltaTime * transitionSpeed);
        }
    }

    private Vector3 GetVisualBoundsOffset(Transform target)
    {
        Renderer r = target.GetComponentInChildren<Renderer>();
        return r != null ? (r.bounds.center - target.position) : Vector3.zero;
    }
}