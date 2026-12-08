using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class OrganExplodeController : MonoBehaviour
{
    [Header("Explosion Settings")]
    [Tooltip("Distance multiplier relative to organ local bounds.")]
    [SerializeField] private float explodeDistance = 0.65f;
    [SerializeField] private float transitionSpeed = 6f;

    [Header("Editor / Desktop Testing")]
    [SerializeField] private bool enableKeyboardTest = true;

    private class SubPartData
    {
        public Transform partTransform;
        public Vector3 originalLocalPos;
        public Vector3 explodeDirection;
    }

    private readonly List<SubPartData> subParts = new List<SubPartData>();
    private float currentFactor = 0f;
    private float targetFactor = 0f;

    public bool IsExploded => targetFactor > 0.5f;

    private void Awake()
    {
        CacheSubParts();
    }

    private void CacheSubParts()
    {
        subParts.Clear();
        MeshRenderer[] renderers = GetComponentsInChildren<MeshRenderer>(true);
        if (renderers.Length == 0) return;

        Vector3 localCenter = Vector3.zero;
        int count = 0;

        foreach (var r in renderers)
        {
            if (r.transform == transform) continue;
            localCenter += transform.InverseTransformPoint(r.bounds.center);
            count++;
        }

        if (count > 0) localCenter /= count;

        foreach (var r in renderers)
        {
            if (r.transform == transform) continue;

            if (subParts.Exists(p => p.partTransform == r.transform)) continue;

            Vector3 partLocalCenter = transform.InverseTransformPoint(r.bounds.center);
            Vector3 dir = partLocalCenter - localCenter;

            if (dir.sqrMagnitude < 0.0001f)
            {
                dir = Random.onUnitSphere;
            }

            subParts.Add(new SubPartData
            {
                partTransform = r.transform,
                originalLocalPos = r.transform.localPosition,
                explodeDirection = dir.normalized * dir.magnitude
            });
        }
    }

    private void Update()
    {
        if (enableKeyboardTest && Keyboard.current != null)
        {
            if (Keyboard.current.eKey.wasPressedThisFrame) Explode();
            if (Keyboard.current.rKey.wasPressedThisFrame) Reassemble();
        }

        var selector = GetComponent<OrganPartSelector>();
        if (selector != null && selector.HasSelection) return;

        if (Mathf.Abs(currentFactor - targetFactor) > 0.0005f)
        {
            currentFactor = Mathf.Lerp(currentFactor, targetFactor, Time.deltaTime * transitionSpeed);
            ApplyPositions(currentFactor);
        }
    }

    public void Explode()
    {
        targetFactor = 1f;
    }

    public void Reassemble()
    {
        targetFactor = 0f;
    }

    public void ToggleExplode()
    {
        targetFactor = IsExploded ? 0f : 1f;
    }

    private void ApplyPositions(float factor)
    {
        foreach (var part in subParts)
        {
            if (part.partTransform == null) continue;
            part.partTransform.localPosition = part.originalLocalPos + (part.explodeDirection * explodeDistance * factor);
        }
    }
}