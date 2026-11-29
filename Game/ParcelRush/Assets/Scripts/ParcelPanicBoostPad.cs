using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class ParcelPanicBoostPad : MonoBehaviour
{
    private Renderer padRenderer;
    private Color readyColor;
    private float readyAgainAt;

    private void Awake()
    {
        BoxCollider trigger = GetComponent<BoxCollider>();
        trigger.isTrigger = true;
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        padRenderer = GetComponent<Renderer>();
        if (padRenderer != null)
            readyColor = padRenderer.sharedMaterial.color;
    }

    private void Update()
    {
        if (padRenderer != null && readyAgainAt > 0f && Time.time >= readyAgainAt)
        {
            padRenderer.material.color = readyColor;
            readyAgainAt = 0f;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player") || Time.time < readyAgainAt)
            return;
        ParcelPanicPresentationRuntime runtime = ParcelPanicPresentationRuntime.Instance;
        if (runtime == null)
            return;
        runtime.RefillBoost();
        readyAgainAt = Time.time + 10f;
        if (padRenderer != null)
            padRenderer.material.color = new Color(0.18f, 0.25f, 0.31f);
    }
}
