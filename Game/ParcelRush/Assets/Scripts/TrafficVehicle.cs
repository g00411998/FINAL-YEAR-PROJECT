using UnityEngine;

[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class TrafficVehicle : MonoBehaviour
{
    private Vector3[] route;
    private int nextWaypoint;
    private float speed;
    private bool stopped;

    public void Initialize(Vector3[] path, int startIndex, float moveSpeed, Material paint)
    {
        route = path;
        speed = moveSpeed;
        nextWaypoint = (startIndex + 1) % route.Length;
        transform.position = route[startIndex];
        transform.position = new Vector3(transform.position.x, 0f, transform.position.z);

        BoxCollider hitbox = GetComponent<BoxCollider>();
        hitbox.isTrigger = true;
        hitbox.center = new Vector3(0f, 0.66f, 0f);
        hitbox.size = new Vector3(1.5f, 1.3f, 2.8f);

        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        body.interpolation = RigidbodyInterpolation.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

        CreatePart("Body", new Vector3(0f, 0.52f, 0f), new Vector3(1.35f, 0.54f, 2.65f), paint);
        CreatePart("Cabin", new Vector3(0f, 0.95f, -0.18f), new Vector3(1.08f, 0.42f, 1.2f), Material("Traffic Glass", new Color(0.34f, 0.72f, 0.86f)));
        CreatePart("Bonnet", new Vector3(0f, 0.79f, 0.78f), new Vector3(1.15f, 0.18f, 0.75f), paint);
        CreatePart("Front Bumper", new Vector3(0f, 0.28f, 1.31f), new Vector3(1.38f, 0.16f, 0.12f), Material("Traffic Trim", new Color(0.12f, 0.15f, 0.22f)));
        CreatePart("Rear Bumper", new Vector3(0f, 0.28f, -1.31f), new Vector3(1.38f, 0.16f, 0.12f), Material("Traffic Trim", new Color(0.12f, 0.15f, 0.22f)));
        CreatePart("Left Headlight", new Vector3(-0.43f, 0.62f, 1.31f), new Vector3(0.24f, 0.15f, 0.06f), Material("Headlights", new Color(1f, 0.87f, 0.48f)));
        CreatePart("Right Headlight", new Vector3(0.43f, 0.62f, 1.31f), new Vector3(0.24f, 0.15f, 0.06f), Material("Headlights", new Color(1f, 0.87f, 0.48f)));
        CreatePart("Left Tail Light", new Vector3(-0.43f, 0.62f, -1.31f), new Vector3(0.24f, 0.15f, 0.06f), Material("Tail Lights", new Color(0.95f, 0.19f, 0.18f)));
        CreatePart("Right Tail Light", new Vector3(0.43f, 0.62f, -1.31f), new Vector3(0.24f, 0.15f, 0.06f), Material("Tail Lights", new Color(0.95f, 0.19f, 0.18f)));

        for (int side = -1; side <= 1; side += 2)
        {
            for (int axle = -1; axle <= 1; axle += 2)
            {
                GameObject wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                wheel.name = side < 0 ? "Left Wheel" : "Right Wheel";
                wheel.transform.SetParent(transform, false);
                wheel.transform.localPosition = new Vector3(side * 0.69f, 0.27f, axle * 0.86f);
                wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheel.transform.localScale = new Vector3(0.39f, 0.11f, 0.39f);
                wheel.GetComponent<Renderer>().sharedMaterial = Material("Traffic Tyres", new Color(0.09f, 0.10f, 0.13f));
                Collider wheelCollider = wheel.GetComponent<Collider>();
                if (wheelCollider != null)
                    wheelCollider.enabled = false;
            }
        }

        PointTowardsNextWaypoint();
    }

    public void SetStopped(bool value)
    {
        stopped = value;
    }

    private void Update()
    {
        if (stopped || route == null || route.Length < 2 || Time.timeScale == 0f)
            return;

        Vector3 target = route[nextWaypoint];
        target.y = transform.position.y;
        Vector3 offset = target - transform.position;
        if (offset.sqrMagnitude <= 1f)
        {
            nextWaypoint = (nextWaypoint + 1) % route.Length;
            PointTowardsNextWaypoint();
            return;
        }

        transform.position += offset.normalized * speed * Time.deltaTime;
        if (offset.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(offset.normalized, Vector3.up), Time.deltaTime * 4f);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player") && ParcelPanicPresentationRuntime.Instance != null)
            ParcelPanicPresentationRuntime.Instance.OnTrafficHit();
    }

    private void PointTowardsNextWaypoint()
    {
        if (route == null || route.Length == 0)
            return;
        Vector3 direction = route[nextWaypoint] - transform.position;
        direction.y = 0f;
        if (direction.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);
    }

    private GameObject CreatePart(string partName, Vector3 localPosition, Vector3 scale, Material material)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
        part.name = partName;
        part.transform.SetParent(transform, false);
        part.transform.localPosition = localPosition;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = material;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null)
            collider.enabled = false;
        return part;
    }

    private static Material Material(string name, Color color)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");
        return new Material(shader) { name = name, color = color };
    }
}
