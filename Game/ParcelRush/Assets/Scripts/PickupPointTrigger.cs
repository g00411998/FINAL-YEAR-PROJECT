using TMPro;
using UnityEngine;

public class PickupPointTrigger : MonoBehaviour
{
    public TMP_Text currentJobText;
    public GameObject parcelVisual;

    public static bool ParcelPickedUp { get; private set; }
    private bool pickedUp = false;

    private void Start()
    {
        if (ParcelPanicPresentationRuntime.Instance == null)
            ParcelPickedUp = false;

        if (parcelVisual != null)
            parcelVisual.SetActive(false);
    }

    private void OnTriggerEnter(Collider other)
    {
        ParcelPanicPresentationRuntime runtime = ParcelPanicPresentationRuntime.Instance;
        if (runtime != null)
        {
            runtime.TryPickup(this, other);
            return;
        }

        if (pickedUp || !other.CompareTag("Player"))
            return;

        CollectParcel();
        if (currentJobText != null)
            currentJobText.text = "CURRENT JOB\nDeliver the parcel to the purple point";
    }

    public void ResetForOrder()
    {
        pickedUp = false;
        ParcelPickedUp = false;
        if (parcelVisual != null)
            parcelVisual.SetActive(false);
    }

    public void CollectParcel()
    {
        if (pickedUp)
            return;
        pickedUp = true;
        ParcelPickedUp = true;
        if (parcelVisual != null)
            parcelVisual.SetActive(true);
        gameObject.SetActive(false);
    }
}
