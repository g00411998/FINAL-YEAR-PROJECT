using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class ParcelPanicPresentationRuntime : MonoBehaviour
{
    private enum RoundState
    {
        Menu,
        Playing,
        Paused,
        Results
    }

    private struct RoadSegment
    {
        public Vector2 Start;
        public Vector2 End;
        public float Width;
        public float Top;
        public Material Material;
    }

    private struct RoadPatch
    {
        public Vector2 Position;
        public float Size;
        public float Height;
        public Material Material;
    }

    private sealed class PatchMesh
    {
        public readonly List<Vector3> Vertices = new List<Vector3>();
        public readonly List<int> Triangles = new List<int>();
    }

    private sealed class DriftingCloud
    {
        public Transform Transform;
        public float Speed;
    }

    private const string BestScoreKey = "ParcelPanic.Presentation.BestScore";
    private const int CoinsPerDelivery = 50;
    private static readonly Color ShopColor = new Color(0.90f, 0.42f, 0.12f);
    private static readonly Color SettingsColor = new Color(0.11f, 0.56f, 0.48f);
    private static readonly Vector3[] PickupPositions =
    {
        new Vector3(-20.5f, 0.42f, 17.2f),
        new Vector3(-48f, 0.42f, 0f),
        new Vector3(0f, 0.42f, 55f),
        new Vector3(48f, 0.42f, 39f),
        new Vector3(10f, 0.42f, -54f)
    };
    private static readonly Vector3[] DeliveryPositions =
    {
        new Vector3(20.5f, 0.42f, -17.2f),
        new Vector3(48f, 0.42f, 0f),
        new Vector3(0f, 0.42f, -55f),
        new Vector3(-48f, 0.42f, -39f),
        new Vector3(-10f, 0.42f, 54f)
    };
    private static readonly Vector2[] TownLoop =
    {
        new Vector2(-18f, -9f), new Vector2(-12f, -15f), new Vector2(10f, -15f),
        new Vector2(18f, -8f), new Vector2(18f, 8f), new Vector2(10f, 15f),
        new Vector2(-12f, 15f), new Vector2(-18f, 9f)
    };

    public static ParcelPanicPresentationRuntime Instance { get; private set; }

    private readonly List<TrafficVehicle> traffic = new List<TrafficVehicle>();
    private readonly List<DriftingCloud> clouds = new List<DriftingCloud>();
    private PickupPointTrigger pickupPoint;
    private DeliveryPointTrigger deliveryPoint;
    private ThirdPersonCourierController courierController;
    private ThirdPersonCamera orbitCamera;
    private Transform courier;
    private CharacterController courierBody;
    private Vector3 courierStartPosition;
    private Quaternion courierStartRotation;
    private Animator courierAnimator;
    private CourierOutfits courierOutfits;
    private GameObject parcelVisual;
    private Canvas presentationCanvas;
    private TMP_Text timerLabel;
    private TMP_Text scoreLabel;
    private TMP_Text comboLabel;
    private TMP_Text objectiveLabel;
    private TMP_Text abilityLabel;
    private TMP_Text toastLabel;
    private GameObject toastCard;
    private Image timerImage;
    private Camera minimapCamera;
    private RenderTexture minimapTexture;
    private Sprite circularSprite;
    private Sprite courierArrowSprite;
    private RectTransform minimapRect;
    private RectTransform playerMapIcon;
    private RectTransform pickupMapIcon;
    private RectTransform deliveryMapIcon;
    private RectTransform routeLineRect;
    private Image routeLineImage;
    private GameObject menuOverlay;
    private GameObject helpOverlay;
    private GameObject pauseOverlay;
    private GameObject resultsOverlay;
    private TMP_Text menuBody;
    private GameObject shopOverlay;
    private TMP_Text shopCoinsLabel;
    private TMP_Text shopMessageLabel;
    private TMP_Text[] shopButtonLabels;
    private int roundCoins;
    private TMP_Text resultsBody;
    private TMP_Text pauseBody;
    private Image[] resultStars;
    private Sprite starSprite;
    private RoundState state = RoundState.Menu;
    private float timeRemaining = 120f;
    private float boostRemaining;
    private float trafficStopRemaining;
    private float trafficCooldown;
    private float nextOrderAt;
    private float toastUntil;
    private float nextTrafficHitAt;
    private int score;
    private int deliveries;
    private int combo;
    private int bestCombo;
    private int orderIndex;
    private int boostCharges = 1;
    private bool hasParcel;
    private float pickupClipLength;
    private float dropoffClipLength;
    private bool courierBusy;
    private float courierLockedUntil;
    private Vector3 courierFacePoint;
    private SkinnedMeshRenderer courierParcel;
    private GameObject deliveredParcel;
    private bool dropBoxPending;
    private float dropBoxAt;
    private bool orderTransitionPending;
    private bool trafficPaused;
    private int bestScore;
    private ParcelPanicAudio sound;
    private GameObject settingsOverlay;
    private GameObject settingsReturn;
    private TMP_Text muteButtonLabel;
    private int lastShownSecond;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void BootstrapPresentationScene()
    {
        if (SceneManager.GetActiveScene().name != "ParcelPanic_Presentation")
            return;
        if (FindAnyObjectByType<ParcelPanicPresentationRuntime>(FindObjectsInactive.Include) != null)
            return;
        new GameObject("Parcel Panic Presentation Runtime").AddComponent<ParcelPanicPresentationRuntime>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        sound = gameObject.AddComponent<ParcelPanicAudio>();
    }

    private void Start()
    {
        timeRemaining = 120f;
        bestScore = PlayerPrefs.GetInt(BestScoreKey, 0);
        pickupPoint = FindAnyObjectByType<PickupPointTrigger>(FindObjectsInactive.Include);
        deliveryPoint = FindAnyObjectByType<DeliveryPointTrigger>(FindObjectsInactive.Include);
        GameObject playerObject = GameObject.FindWithTag("Player");
        if (playerObject != null)
        {
            courier = playerObject.transform;
            courierBody = playerObject.GetComponent<CharacterController>();
            courierStartPosition = courier.position;
            courierStartRotation = courier.rotation;
            courierController = playerObject.GetComponent<ThirdPersonCourierController>();
            parcelVisual = pickupPoint != null ? pickupPoint.parcelVisual : null;
        }
        Camera mainCamera = Camera.main;
        if (mainCamera != null)
            orbitCamera = mainCamera.GetComponent<ThirdPersonCamera>();
        if (orbitCamera == null)
            orbitCamera = FindAnyObjectByType<ThirdPersonCamera>(FindObjectsInactive.Include);
        if (orbitCamera != null && courier != null && orbitCamera.target == null)
            orbitCamera.target = courier;
        SetupCourierVisual();
        SetupEnvironment();
        RepairRoadJunctions();
        CreateClouds();
        CreateTraffic();
        CreateBoostPads();
        BuildInterface();
        ResetRoundData();
        SetControlsEnabled(false);
        Time.timeScale = 0f;
        ShowOverlay(menuOverlay);
        SetCursor(false);
        UpdateHud();
    }

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.M))
            ToggleMute();
        if (state != RoundState.Playing)
        {
            SetCursor(false);
            DriftClouds(Time.unscaledDeltaTime);
            return;
        }

        SetCursor(true);
        DriftClouds(Time.unscaledDeltaTime);
        timeRemaining = Mathf.Max(0f, timeRemaining - Time.deltaTime);
        int shownSecond = Mathf.CeilToInt(timeRemaining);
        if (shownSecond != lastShownSecond)
        {
            lastShownSecond = shownSecond;
            if (shownSecond > 0 && shownSecond <= 10)
                sound.PlayTick(shownSecond <= 5);
        }
        boostRemaining = Mathf.Max(0f, boostRemaining - Time.deltaTime);
        trafficCooldown = Mathf.Max(0f, trafficCooldown - Time.deltaTime);
        if (trafficPaused)
        {
            trafficStopRemaining = Mathf.Max(0f, trafficStopRemaining - Time.deltaTime);
            if (trafficStopRemaining <= 0f)
                SetTrafficPaused(false);
        }
        if (boostRemaining <= 0f && courierController != null)
            courierController.SetBoostActive(false);
        if (orderTransitionPending && Time.time >= nextOrderAt)
        {
            orderTransitionPending = false;
            BeginOrder(orderIndex + 1);
        }
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            PauseRound();
            return;
        }
        if (Input.GetKeyDown(KeyCode.E))
            ActivateBoost();
        if (Input.GetKeyDown(KeyCode.F))
            PauseTraffic();
        if (Input.GetKeyDown(KeyCode.C))
            ChangeOutfit();
        if (courierBusy)
            UpdateCourierAnimation();
        if (courierAnimator != null && courierController != null)
            courierAnimator.SetBool("Moving", !courierBusy && courierController.IsMoving);
        if (timeRemaining <= 0f)
        {
            FinishRound("TIME'S UP");
            return;
        }
        if (toastCard != null && Time.unscaledTime >= toastUntil)
            toastCard.SetActive(false);
        UpdateHud();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            if (minimapCamera != null)
                minimapCamera.targetTexture = null;
            if (minimapTexture != null)
            {
                minimapTexture.Release();
                Destroy(minimapTexture);
            }
            if (circularSprite != null)
            {
                Texture2D texture = circularSprite.texture;
                Destroy(circularSprite);
                if (texture != null)
                    Destroy(texture);
            }
            if (courierArrowSprite != null)
            {
                Texture2D texture = courierArrowSprite.texture;
                Destroy(courierArrowSprite);
                if (texture != null)
                    Destroy(texture);
            }
            if (starSprite != null)
            {
                Texture2D texture = starSprite.texture;
                Destroy(starSprite);
                if (texture != null)
                    Destroy(texture);
            }
        }
    }

    public void TryPickup(PickupPointTrigger trigger, Collider other)
    {
        if (state != RoundState.Playing || trigger != pickupPoint || hasParcel || !other.CompareTag("Player"))
            return;
        hasParcel = true;
        trigger.CollectParcel();
        if (parcelVisual != null)
            parcelVisual.SetActive(true);
        PlayCourierAnimation("Pickup", pickupClipLength, trigger.transform.position);
        sound.PlayPickup();
        ShowToast("PARCEL COLLECTED  •  DELIVER TO THE PURPLE MARKER", new Color(1f, 0.79f, 0.19f));
        UpdateHud();
    }

    private void PlayCourierAnimation(string trigger, float clipLength, Vector3 markerSpot)
    {
        if (courierAnimator == null || courierController == null || clipLength <= 0f)
            return;
        courierBusy = true;
        courierLockedUntil = Time.time + clipLength * 0.92f;
        courierFacePoint = markerSpot;
        courierController.enabled = false;
        courierAnimator.SetBool("Moving", false);
        courierAnimator.SetTrigger(trigger);
    }

    private void UpdateCourierAnimation()
    {
        Vector3 toParcel = courierFacePoint - courier.position;
        toParcel.y = 0f;
        if (toParcel.sqrMagnitude > 0.01f)
            courier.rotation = Quaternion.RotateTowards(courier.rotation, Quaternion.LookRotation(toParcel), 540f * Time.deltaTime);
        // fall while the controller is off
        if (courierBody != null && courierBody.enabled)
            courierBody.Move(Vector3.down * 6f * Time.deltaTime);
        if (dropBoxPending && Time.time >= dropBoxAt)
        {
            dropBoxPending = false;
            LeaveParcelOnGround();
        }
        if (Time.time < courierLockedUntil)
            return;
        courierBusy = false;
        if (courierController != null)
            courierController.enabled = true;
    }

    private void StopCourierAnimation()
    {
        dropBoxPending = false;
        if (!courierBusy)
            return;
        courierBusy = false;
        if (courierAnimator != null)
        {
            courierAnimator.ResetTrigger("Pickup");
            courierAnimator.ResetTrigger("Dropoff");
            courierAnimator.Play("Idle", 0, 0f);
        }
    }

    // the box touches the ground at frame 45 of the Dropoff animation
    private const float DropoffBoxDown = 45f / 59f;

    private void PlayDropoffAnimation(Vector3 markerSpot)
    {
        PlayCourierAnimation("Dropoff", dropoffClipLength, markerSpot);
        dropBoxPending = courierBusy && courierParcel != null;
        dropBoxAt = Time.time + dropoffClipLength * DropoffBoxDown;
    }

    private void LeaveParcelOnGround()
    {
        RemoveDeliveredParcel();
        Mesh mesh = new Mesh();
        mesh.name = "Delivered Parcel";
        courierParcel.BakeMesh(mesh, true);
        deliveredParcel = new GameObject("Delivered Parcel");
        deliveredParcel.transform.SetPositionAndRotation(courierParcel.transform.position, courierParcel.transform.rotation);
        deliveredParcel.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer box = deliveredParcel.AddComponent<MeshRenderer>();
        box.sharedMaterials = courierParcel.sharedMaterials;
        box.shadowCastingMode = ShadowCastingMode.On;
    }

    private void RemoveDeliveredParcel()
    {
        if (deliveredParcel == null)
            return;
        MeshFilter filter = deliveredParcel.GetComponent<MeshFilter>();
        if (filter != null)
            Destroy(filter.sharedMesh);
        Destroy(deliveredParcel);
        deliveredParcel = null;
    }

    public void TryDeliver(DeliveryPointTrigger trigger, Collider other)
    {
        if (state != RoundState.Playing || trigger != deliveryPoint || !hasParcel || !other.CompareTag("Player"))
            return;
        hasParcel = false;
        deliveries++;
        combo++;
        bestCombo = Mathf.Max(bestCombo, combo);
        int timeBonus = Mathf.RoundToInt(Mathf.Clamp(timeRemaining / 120f, 0f, 1f) * 50f);
        int comboBonus = Mathf.Max(0, combo - 1) * 25;
        int earned = 100 + timeBonus + comboBonus;
        score += earned;
        boostCharges = Mathf.Min(3, boostCharges + 1);
        if (parcelVisual != null)
            parcelVisual.SetActive(false);
        trigger.MarkDelivered();
        if (pickupPoint != null)
            pickupPoint.gameObject.SetActive(false);
        if (deliveryPoint != null)
            deliveryPoint.gameObject.SetActive(false);
        orderTransitionPending = true;
        nextOrderAt = Time.time + 1.6f;
        PlayDropoffAnimation(trigger.transform.position);
        sound.PlayDelivery();
        CourierOutfits.AddCoins(CoinsPerDelivery);
        roundCoins += CoinsPerDelivery;
        ShowToast("DELIVERY COMPLETE  •  +" + earned + "  •  COMBO x" + combo + "  •  +" + CoinsPerDelivery + " COINS", new Color(0.58f, 0.94f, 0.51f));
        UpdateHud();
    }

    public void OnTrafficHit()
    {
        if (state != RoundState.Playing || Time.time < nextTrafficHitAt)
            return;
        nextTrafficHitAt = Time.time + 1.1f;
        combo = 0;
        score = Mathf.Max(0, score - 25);
        sound.PlayHorn();
        ShowToast("TRAFFIC HIT  •  COMBO LOST  •  -25", new Color(1f, 0.43f, 0.37f));
        UpdateHud();
    }

    public void RefillBoost()
    {
        if (state != RoundState.Playing)
            return;
        boostCharges = Mathf.Min(3, boostCharges + 1);
        ShowToast("BOOST CHARGED  •  PRESS E", new Color(0.34f, 0.88f, 1f));
        UpdateHud();
    }

    private void ResetRoundData()
    {
        score = 0;
        deliveries = 0;
        combo = 0;
        bestCombo = 0;
        orderIndex = 0;
        boostCharges = 1;
        boostRemaining = 0f;
        trafficCooldown = 0f;
        trafficStopRemaining = 0f;
        SetTrafficPaused(false);
        StopCourierAnimation();
        RemoveDeliveredParcel();
        roundCoins = 0;
        hasParcel = false;
        orderTransitionPending = false;
        timeRemaining = 120f;
        lastShownSecond = Mathf.CeilToInt(timeRemaining);
        if (parcelVisual != null)
            parcelVisual.SetActive(false);
    }

    private void BeginOrder(int nextIndex)
    {
        orderIndex = nextIndex % PickupPositions.Length;
        hasParcel = false;
        if (parcelVisual != null)
            parcelVisual.SetActive(false);
        if (pickupPoint != null)
        {
            pickupPoint.gameObject.SetActive(true);
            pickupPoint.transform.position = PickupPositions[orderIndex];
            pickupPoint.ResetForOrder();
        }
        if (deliveryPoint != null)
        {
            deliveryPoint.gameObject.SetActive(true);
            deliveryPoint.transform.position = DeliveryPositions[orderIndex];
            deliveryPoint.ResetForOrder();
        }
        UpdateHud();
    }

    private void StartRound()
    {
        ResetRoundData();
        MoveCourierToStart();
        BeginOrder(0);
        state = RoundState.Playing;
        SetControlsEnabled(true);
        Time.timeScale = 1f;
        sound.SetMusicQuiet(false);
        ShowOverlay(null);
        ShowToast("ROUND START  •  PICK UP THE YELLOW PARCEL", new Color(1f, 0.79f, 0.19f));
        UpdateHud();
    }

    private void MoveCourierToStart()
    {
        if (courier == null)
            return;
        if (courierBody != null)
            courierBody.enabled = false;   // the body must be off, or it puts the courier back
        courier.SetPositionAndRotation(courierStartPosition, courierStartRotation);
        if (courierBody != null)
            courierBody.enabled = true;
    }

    private void PauseRound()
    {
        if (state != RoundState.Playing)
            return;
        state = RoundState.Paused;
        if (pauseBody != null)
            pauseBody.text = PauseText();
        Time.timeScale = 0f;
        sound.SetMusicQuiet(true);
        SetControlsEnabled(false);
        ShowOverlay(pauseOverlay);
    }

    private void ResumeRound()
    {
        if (state != RoundState.Paused)
            return;
        state = RoundState.Playing;
        Time.timeScale = 1f;
        sound.SetMusicQuiet(false);
        SetControlsEnabled(true);
        ShowOverlay(null);
    }

    private void FinishRound(string title)
    {
        state = RoundState.Results;
        Time.timeScale = 0f;
        sound.SetMusicQuiet(true);
        sound.PlayTimesUp();
        SetControlsEnabled(false);
        if (score > bestScore)
        {
            bestScore = score;
            PlayerPrefs.SetInt(BestScoreKey, bestScore);
            PlayerPrefs.Save();
        }
        int stars = deliveries >= 4 && timeRemaining >= 25f ? 3 : deliveries >= 2 ? 2 : deliveries >= 1 ? 1 : 0;
        // pictures, because the font has no star letter
        if (resultStars != null)
            for (int i = 0; i < resultStars.Length; i++)
                resultStars[i].color = i < stars ? new Color(1f, 0.79f, 0.19f) : new Color(1f, 1f, 1f, 0.18f);
        if (resultsBody != null)
        {
            resultsBody.text = "SCORE  " + score.ToString("0000") + "\nDELIVERIES  " + deliveries + "    BEST COMBO  x" + bestCombo + "\nLOCAL BEST  " + bestScore
                               + "\nCOINS  +" + roundCoins + "    YOU HAVE  " + CourierOutfits.Coins;
        }
        TMP_Text titleText = resultsOverlay != null ? resultsOverlay.GetComponentInChildren<TMP_Text>() : null;
        if (titleText != null)
            titleText.text = title;
        ShowOverlay(resultsOverlay);
        SetCursor(false);
    }

    private void ActivateBoost()
    {
        if (boostCharges <= 0 || boostRemaining > 0f)
        {
            ShowToast(boostRemaining > 0f ? "BOOST ACTIVE" : "FIND A CYAN BOOST PAD", new Color(0.34f, 0.88f, 1f));
            return;
        }
        boostCharges--;
        boostRemaining = 4f;
        if (courierController != null)
            courierController.SetBoostActive(true);
        ShowToast("TURBO BOOST  •  4 SECONDS", new Color(0.34f, 0.88f, 1f));
        UpdateHud();
    }

    private void PauseTraffic()
    {
        if (trafficCooldown > 0f)
        {
            ShowToast("TRAFFIC CONTROL READY IN " + Mathf.CeilToInt(trafficCooldown) + "s", new Color(0.51f, 0.87f, 1f));
            return;
        }
        trafficCooldown = 22f;
        trafficStopRemaining = 5f;
        SetTrafficPaused(true);
        ShowToast("TRAFFIC PAUSED  •  5 SECONDS", new Color(0.51f, 0.87f, 1f));
    }

    private void SetTrafficPaused(bool paused)
    {
        trafficPaused = paused;
        for (int i = 0; i < traffic.Count; i++)
            if (traffic[i] != null)
                traffic[i].SetStopped(paused);
    }

    private void SetControlsEnabled(bool enabled)
    {
        if (courierController != null)
        {
            courierController.enabled = enabled && !courierBusy;
            courierController.SetBoostActive(enabled && boostRemaining > 0f);
        }
        if (orbitCamera != null)
            orbitCamera.enabled = enabled;
    }

    private void SetCursor(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }

    private void SetupCourierVisual()
    {
        if (courier == null)
            return;
        if (courierController != null && orbitCamera != null)
            courierController.cameraTransform = orbitCamera.transform;
        GameObject prefab = Resources.Load<GameObject>("Models/Courier/ParcelPanicCourier");
        if (prefab == null)
            return;
        MeshRenderer placeholder = courier.GetComponent<MeshRenderer>();
        if (placeholder != null)
            placeholder.enabled = false;
        GameObject visual = Instantiate(prefab, courier, false);
        visual.name = "Courier Character Model";
        visual.transform.localPosition = new Vector3(0f, -1.08f, 0f);
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;
        Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].enabled = true;
            renderers[i].shadowCastingMode = ShadowCastingMode.On;
            renderers[i].receiveShadows = true;
        }
        courierOutfits = visual.AddComponent<CourierOutfits>();
        courierAnimator = visual.GetComponent<Animator>();
        if (courierAnimator == null)
            courierAnimator = visual.AddComponent<Animator>();
        RuntimeAnimatorController controller = Resources.Load<RuntimeAnimatorController>("Models/Courier/ParcelPanicCourierController");
        if (controller != null)
            courierAnimator.runtimeAnimatorController = controller;
        if (courierAnimator.avatar == null)
        {
            Avatar[] avatars = Resources.LoadAll<Avatar>("Models/Courier");
            if (avatars.Length > 0)
                courierAnimator.avatar = avatars[0];
        }
        courierAnimator.applyRootMotion = false;

        // the Pickup animation puts the parcel in the backpack, so the old back box is not needed
        if (controller != null)
            foreach (AnimationClip clip in controller.animationClips)
            {
                if (clip.name.EndsWith("Pickup", StringComparison.OrdinalIgnoreCase))   // the name is "CourierRig|Pickup"
                    pickupClipLength = clip.length;
                if (clip.name.EndsWith("Dropoff", StringComparison.OrdinalIgnoreCase))
                    dropoffClipLength = clip.length;
            }
        if (pickupClipLength > 0f)
        {
            if (parcelVisual != null)
                parcelVisual.SetActive(false);
            parcelVisual = null;
            if (pickupPoint != null)
                pickupPoint.parcelVisual = null;
        }
        // stops the parcel from disappearing when it moves far from the bag
        foreach (SkinnedMeshRenderer skinned in visual.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            if (skinned.name == "Parcel")
            {
                skinned.updateWhenOffscreen = true;
                courierParcel = skinned;
            }
    }

    private void SetupEnvironment()
    {
        Shader skyShader = Shader.Find("Skybox/Procedural");
        if (skyShader != null)
        {
            Material sky = new Material(skyShader);
            sky.SetFloat("_AtmosphereThickness", 1.1f);
            sky.SetFloat("_Exposure", 1.15f);
            sky.SetFloat("_SunSize", 0.025f);
            sky.SetColor("_SkyTint", new Color(0.72f, 0.85f, 0.98f));
            sky.SetColor("_GroundColor", new Color(0.51f, 0.64f, 0.62f));
            RenderSettings.skybox = sky;
        }
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.62f, 0.77f, 0.91f);
        RenderSettings.ambientEquatorColor = new Color(0.77f, 0.82f, 0.85f);
        RenderSettings.ambientGroundColor = new Color(0.34f, 0.39f, 0.34f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.68f, 0.82f, 0.92f);
        RenderSettings.fogDensity = 0.0018f;
        Light[] lights = FindObjectsByType<Light>(FindObjectsInactive.Include);
        for (int i = 0; i < lights.Length; i++)
        {
            if (lights[i].type != LightType.Directional)
                continue;
            lights[i].color = new Color(1f, 0.92f, 0.81f);
            lights[i].intensity = 1.15f;
            lights[i].shadows = LightShadows.Soft;
            RenderSettings.sun = lights[i];
            break;
        }
        DynamicGI.UpdateEnvironment();
    }

    private void CreateClouds()
    {
        Shader standard = Shader.Find("Standard");
        if (standard == null)
            return;
        Material cloudMaterial = new Material(standard);
        cloudMaterial.color = new Color(0.97f, 0.99f, 1f);
        cloudMaterial.SetFloat("_Glossiness", 0.04f);
        Vector3[] places =
        {
            new Vector3(-55f, 39f, 5f), new Vector3(-24f, 47f, 38f), new Vector3(12f, 43f, 58f),
            new Vector3(47f, 39f, 28f), new Vector3(56f, 45f, -28f), new Vector3(12f, 48f, -54f),
            new Vector3(-38f, 41f, -48f), new Vector3(-60f, 46f, -13f)
        };
        for (int i = 0; i < places.Length; i++)
        {
            GameObject cloud = new GameObject("CloudCluster_" + (i + 1));
            cloud.transform.position = places[i];
            AddCloudPuff(cloud.transform, cloudMaterial, new Vector3(0f, 0f, 0f), new Vector3(10f, 2.8f, 4.5f));
            AddCloudPuff(cloud.transform, cloudMaterial, new Vector3(-3.3f, 0.5f, 0.2f), new Vector3(6f, 3.5f, 4f));
            AddCloudPuff(cloud.transform, cloudMaterial, new Vector3(2.8f, 0.7f, -0.1f), new Vector3(6.5f, 3.9f, 4.8f));
            AddCloudPuff(cloud.transform, cloudMaterial, new Vector3(0.4f, 1.3f, 0.1f), new Vector3(5.8f, 4f, 4.4f));
            clouds.Add(new DriftingCloud { Transform = cloud.transform, Speed = 0.08f + (i % 3) * 0.025f });
        }
    }

    private void AddCloudPuff(Transform parent, Material material, Vector3 localPosition, Vector3 scale)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "CloudPuff";
        puff.layer = 2;
        puff.transform.SetParent(parent, false);
        puff.transform.localPosition = localPosition;
        puff.transform.localScale = scale;
        Collider collider = puff.GetComponent<Collider>();
        if (collider != null)
            Destroy(collider);
        Renderer renderer = puff.GetComponent<Renderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    private void DriftClouds(float deltaTime)
    {
        for (int i = 0; i < clouds.Count; i++)
        {
            Transform cloud = clouds[i].Transform;
            if (cloud == null)
                continue;
            cloud.position += Vector3.right * clouds[i].Speed * deltaTime;
            if (cloud.position.x > 92f)
                cloud.position = new Vector3(-92f, cloud.position.y, cloud.position.z);
        }
    }

    private void RepairRoadJunctions()
    {
        Renderer[] renderers = FindObjectsByType<Renderer>(FindObjectsInactive.Include);
        List<RoadSegment> segments = new List<RoadSegment>();
        Dictionary<Vector2Int, RoadPatch> patches = new Dictionary<Vector2Int, RoadPatch>();
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            string name = renderer.gameObject.name.ToLowerInvariant();
            if (!IsRoadSurfaceName(name))
                continue;
            Vector3 scale = renderer.transform.lossyScale;
            float length = Mathf.Abs(scale.x);
            float width = Mathf.Abs(scale.z);
            if (length < 3.5f || width < 2f || width > 10f || length > 40f)
                continue;
            Vector3 direction3 = renderer.transform.right;
            Vector2 direction = new Vector2(direction3.x, direction3.z).normalized;
            if (direction.sqrMagnitude < 0.5f)
                continue;
            Vector2 center = new Vector2(renderer.transform.position.x, renderer.transform.position.z);
            float top = renderer.bounds.max.y + 0.007f;
            RoadSegment segment = new RoadSegment
            {
                Start = center - direction * length * 0.5f,
                End = center + direction * length * 0.5f,
                Width = width,
                Top = top,
                Material = renderer.sharedMaterial
            };
            segments.Add(segment);
            AddRoadPatch(patches, segment.Start, width + 0.12f, top, renderer.sharedMaterial);
            AddRoadPatch(patches, segment.End, width + 0.12f, top, renderer.sharedMaterial);
        }
        for (int i = 0; i < segments.Count; i++)
        {
            for (int j = i + 1; j < segments.Count; j++)
            {
                RoadSegment a = segments[i];
                RoadSegment b = segments[j];
                Vector2 r = a.End - a.Start;
                Vector2 s = b.End - b.Start;
                float denominator = Cross(r, s);
                if (Mathf.Abs(denominator) < 0.0001f)
                    continue;
                Vector2 offset = b.Start - a.Start;
                float t = Cross(offset, s) / denominator;
                float u = Cross(offset, r) / denominator;
                if (t < -0.02f || t > 1.02f || u < -0.02f || u > 1.02f)
                    continue;
                Vector2 intersection = a.Start + r * t;
                float size = Mathf.Max(a.Width, b.Width) + 0.15f;
                RoadSegment dominant = a.Width >= b.Width ? a : b;
                AddRoadPatch(patches, intersection, size, Mathf.Max(a.Top, b.Top), dominant.Material);
            }
        }
        if (patches.Count == 0)
            return;
        GameObject repairRoot = new GameObject("Connected Asphalt Junctions");
        Dictionary<Material, PatchMesh> byMaterial = new Dictionary<Material, PatchMesh>();
        foreach (RoadPatch patch in patches.Values)
        {
            if (patch.Material == null)
                continue;
            if (!byMaterial.TryGetValue(patch.Material, out PatchMesh data))
            {
                data = new PatchMesh();
                byMaterial.Add(patch.Material, data);
            }
            AddPatchGeometry(data, patch);
        }
        int index = 0;
        foreach (KeyValuePair<Material, PatchMesh> item in byMaterial)
        {
            Mesh mesh = new Mesh { name = "Continuous Road Surface " + index };
            if (item.Value.Vertices.Count > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(item.Value.Vertices);
            mesh.SetTriangles(item.Value.Triangles, 0);
            mesh.RecalculateNormals();
            GameObject surface = new GameObject("Road Junction Surface " + index);
            surface.transform.SetParent(repairRoot.transform, false);
            MeshFilter filter = surface.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            MeshRenderer meshRenderer = surface.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = item.Key;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = true;
            index++;
        }
    }

    private static bool IsRoadSurfaceName(string name)
    {
        bool road = name.Contains("road") || name.Contains("boulevard") || name.Contains("street") || name.Contains("loop") || name.Contains("link");
        return road && !name.Contains("dash") && !name.Contains("mark") && !name.Contains("curb") && !name.Contains("sidewalk") && !name.Contains("crosswalk");
    }

    private static void AddRoadPatch(Dictionary<Vector2Int, RoadPatch> patches, Vector2 position, float size, float top, Material material)
    {
        Vector2Int key = new Vector2Int(Mathf.RoundToInt(position.x * 4f), Mathf.RoundToInt(position.y * 4f));
        if (patches.TryGetValue(key, out RoadPatch old))
        {
            if (size > old.Size)
                old.Material = material;
            old.Position = (old.Position + position) * 0.5f;
            old.Size = Mathf.Max(old.Size, size);
            old.Height = Mathf.Max(old.Height, top);
            patches[key] = old;
            return;
        }
        patches.Add(key, new RoadPatch { Position = position, Size = size, Height = top, Material = material });
    }

    private static void AddPatchGeometry(PatchMesh mesh, RoadPatch patch)
    {
        float half = patch.Size * 0.5f;
        int start = mesh.Vertices.Count;
        Vector2 p = patch.Position;
        float y = patch.Height;
        mesh.Vertices.Add(new Vector3(p.x - half, y, p.y - half));
        mesh.Vertices.Add(new Vector3(p.x - half, y, p.y + half));
        mesh.Vertices.Add(new Vector3(p.x + half, y, p.y + half));
        mesh.Vertices.Add(new Vector3(p.x + half, y, p.y - half));
        mesh.Triangles.Add(start);
        mesh.Triangles.Add(start + 1);
        mesh.Triangles.Add(start + 2);
        mesh.Triangles.Add(start);
        mesh.Triangles.Add(start + 2);
        mesh.Triangles.Add(start + 3);
    }

    private static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    private void CreateTraffic()
    {
        Material[] paints =
        {
            MakeMaterial("Traffic Cyan", new Color(0.11f, 0.58f, 0.86f)),
            MakeMaterial("Traffic Yellow", new Color(1f, 0.66f, 0.08f)),
            MakeMaterial("Traffic Coral", new Color(0.88f, 0.28f, 0.24f))
        };
        int[] starts = { 0, 2, 5 };
        for (int i = 0; i < starts.Length; i++)
        {
            GameObject vehicle = new GameObject("Moving Traffic " + (i + 1));
            TrafficVehicle agent = vehicle.AddComponent<TrafficVehicle>();
            Vector3[] route = new Vector3[TownLoop.Length];
            for (int point = 0; point < TownLoop.Length; point++)
                route[point] = new Vector3(TownLoop[point].x, 0f, TownLoop[point].y);
            agent.Initialize(route, starts[i], 3.2f + i * 0.35f, paints[i]);
            traffic.Add(agent);
        }
    }

    private void CreateBoostPads()
    {
        Material glow = MakeMaterial("Boost Cyan", new Color(0.08f, 0.76f, 0.95f));
        if (glow.HasProperty("_EmissionColor"))
        {
            glow.EnableKeyword("_EMISSION");
            glow.SetColor("_EmissionColor", new Color(0.03f, 0.42f, 0.75f));
        }
        Vector3[] positions = { new Vector3(-5f, 0.19f, 5f), new Vector3(5f, 0.19f, 5f) };
        for (int i = 0; i < positions.Length; i++)
        {
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = "Turbo Boost Pad " + (i + 1);
            pad.transform.position = positions[i];
            pad.transform.localScale = new Vector3(3.6f, 0.12f, 1.25f);
            Renderer renderer = pad.GetComponent<Renderer>();
            renderer.sharedMaterial = glow;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            BoxCollider box = pad.GetComponent<BoxCollider>();
            box.isTrigger = true;
            // taller touch box: the thin pad is below the courier's body
            box.center = new Vector3(0f, 4f, 0f);
            box.size = new Vector3(1f, 9f, 1f);
            Rigidbody body = pad.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            pad.AddComponent<ParcelPanicBoostPad>();
        }
    }

    private void BuildInterface()
    {
        Canvas[] oldCanvases = FindObjectsByType<Canvas>(FindObjectsInactive.Include);
        for (int i = 0; i < oldCanvases.Length; i++)
            if (oldCanvases[i].renderMode != RenderMode.WorldSpace)
                oldCanvases[i].enabled = false;
        EventSystem eventSystem = FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
        if (eventSystem == null)
        {
            GameObject eventObject = new GameObject("Presentation Event System", typeof(EventSystem), typeof(StandaloneInputModule));
            eventSystem = eventObject.GetComponent<EventSystem>();
        }
        if (eventSystem.GetComponent<StandaloneInputModule>() == null)
            eventSystem.gameObject.AddComponent<StandaloneInputModule>();
        GameObject canvasObject = new GameObject("Presentation UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        presentationCanvas = canvasObject.GetComponent<Canvas>();
        presentationCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
        presentationCanvas.sortingOrder = 100;
        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        RectTransform root = (RectTransform)canvasObject.transform;
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = Vector2.zero;
        root.offsetMax = Vector2.zero;
        BuildHud(root);
        menuOverlay = CreateOverlay(
            "PARCEL PANIC",
            MenuText(),
            "START GAME", StartRound, "HOW TO PLAY", ShowHelp, 560f, out menuBody);
        Transform menuCard = menuOverlay.transform.Find("PARCEL PANIC Panel");
        CreateButton("OUTFIT SHOP", menuCard, new Vector2(0.23f, -0.17f), new Vector2(0.77f, -0.05f), ShopColor, ShowShop);
        CreateButton("SETTINGS", menuCard, new Vector2(0.23f, -0.31f), new Vector2(0.77f, -0.19f), SettingsColor, () => ShowSettings(menuOverlay));
        helpOverlay = CreateOverlay(
            "HOW TO PLAY",
            "MOVE  WASD / ARROW KEYS\nCAMERA  MOUSE\nSPRINT  HOLD LEFT SHIFT\nJUMP  SPACE\nTURBO  E  •  use a charge or drive over a cyan pad\nPAUSE TRAFFIC  F  •  short cooldown\nCHANGE OUTFIT  C  •  BUY OUTFITS WITH COINS IN THE SHOP\nPAUSE  ESC     SOUND ON/OFF  M  •  VOLUME IN SETTINGS\n\nYellow means pickup. Purple means delivery. Traffic hits reset your combo.",
            "BACK", ShowMenu, "START GAME", StartRound, 660f, out _);
        pauseOverlay = CreateOverlay(
            "PAUSED",
            PauseText(),
            "RESUME", ResumeRound, "RESTART", StartRound, 500f, out pauseBody);
        resultsOverlay = CreateOverlay(
            "ROUND COMPLETE",
            "", "PLAY AGAIN", StartRound, "MAIN MENU", ShowMenu, 500f, out resultsBody);
        Transform resultsCard = resultsOverlay.transform.Find("ROUND COMPLETE Panel");
        starSprite = CreateStarSprite(128);
        resultStars = new Image[3];
        for (int i = 0; i < resultStars.Length; i++)
        {
            float x = 0.37f + i * 0.09f;
            resultStars[i] = StretchedImage("Star " + (i + 1), resultsCard, new Vector2(x, 0.645f), new Vector2(x + 0.08f, 0.765f), Color.white);
            resultStars[i].sprite = starSprite;
            resultStars[i].preserveAspect = true;
        }
        Transform pauseCard = pauseOverlay.transform.Find("PAUSED Panel");
        CreateButton("SETTINGS", pauseCard, new Vector2(0.23f, -0.17f), new Vector2(0.77f, -0.05f), SettingsColor, () => ShowSettings(pauseOverlay));
        BuildSettings();
        BuildShop();
        ShowOverlay(menuOverlay);
    }

    private void BuildHud(Transform parent)
    {
        RectTransform timeCard = CreateCard("Time Card", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -24f), new Vector2(245f, 82f), new Vector2(0f, 1f));
        RectTransform scoreCard = CreateCard("Score Card", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -24f), new Vector2(280f, 82f), new Vector2(0.5f, 1f));
        RectTransform comboCard = CreateCard("Combo Card", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -24f), new Vector2(250f, 82f), new Vector2(1f, 1f));
        timerImage = timeCard.GetComponent<Image>();
        timerLabel = CreateLabel("TIME 02:00", timeCard, new Vector2(0.08f, 0.06f), new Vector2(0.92f, 0.94f), 29f, TextAlignmentOptions.Center, Color.white);
        scoreLabel = CreateLabel("SCORE 0000", scoreCard, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), 28f, TextAlignmentOptions.Center, new Color(1f, 0.81f, 0.27f));
        comboLabel = CreateLabel("COMBO x0", comboCard, new Vector2(0.06f, 0.06f), new Vector2(0.94f, 0.94f), 28f, TextAlignmentOptions.Center, new Color(0.62f, 0.89f, 1f));
        RectTransform objectiveCard = CreateCard("Objective Card", parent, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -122f), new Vector2(420f, 90f), new Vector2(0f, 1f));
        objectiveLabel = CreateLabel("PICK UP THE PARCEL", objectiveCard, new Vector2(0.06f, 0.1f), new Vector2(0.94f, 0.9f), 22f, TextAlignmentOptions.Left, Color.white);
        RectTransform abilityCard = CreateCard("Ability Card", parent, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-28f, 22f), new Vector2(420f, 60f), new Vector2(1f, 0f));
        abilityLabel = CreateLabel("TURBO 1  •  E     TRAFFIC STOP  •  F", abilityCard, new Vector2(0.05f, 0.05f), new Vector2(0.95f, 0.95f), 16f, TextAlignmentOptions.Center, Color.white);
        RectTransform toastRect = CreateCard("Toast Card", parent, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(900f, 64f), new Vector2(0.5f, 1f));
        toastCard = toastRect.gameObject;
        toastLabel = CreateLabel("", toastRect, new Vector2(0.03f, 0.05f), new Vector2(0.97f, 0.95f), 26f, TextAlignmentOptions.Center, Color.white);
        toastLabel.fontStyle = FontStyles.Bold;
        toastCard.SetActive(false);
        CreateLabel("WASD MOVE   •   MOUSE CAMERA   •   SHIFT SPRINT   •   SPACE JUMP   •   C OUTFIT   •   M SOUND ON/OFF", parent, new Vector2(0.18f, 0.015f), new Vector2(0.82f, 0.065f), 16f, TextAlignmentOptions.Center, new Color(0.88f, 0.93f, 1f));
        CreateMinimap(parent);
    }

    private void CreateMinimap(Transform parent)
    {
        RectTransform card = CreateCard("Route Map Card", parent, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -122f), new Vector2(250f, 262f), new Vector2(1f, 1f));
        CreateLabel("CITY MAP", card, new Vector2(0.08f, 0.87f), new Vector2(0.92f, 0.98f), 17f, TextAlignmentOptions.Center, new Color(0.72f, 0.89f, 1f));
        circularSprite = CreateCircleSprite(128);
        GameObject mapMaskObject = new GameObject("Circular City Map", typeof(RectTransform), typeof(Image), typeof(Mask));
        mapMaskObject.transform.SetParent(card, false);
        RectTransform mapMaskRect = mapMaskObject.GetComponent<RectTransform>();
        mapMaskRect.anchorMin = new Vector2(0.5f, 0.5f);
        mapMaskRect.anchorMax = new Vector2(0.5f, 0.5f);
        mapMaskRect.pivot = new Vector2(0.5f, 0.5f);
        mapMaskRect.anchoredPosition = new Vector2(0f, -12f);
        mapMaskRect.sizeDelta = new Vector2(194f, 194f);
        Image mapMaskImage = mapMaskObject.GetComponent<Image>();
        mapMaskImage.sprite = circularSprite;
        mapMaskImage.color = Color.white;
        mapMaskObject.GetComponent<Mask>().showMaskGraphic = false;
        GameObject rawMapObject = new GameObject("Map Render", typeof(RectTransform), typeof(RawImage));
        rawMapObject.transform.SetParent(mapMaskObject.transform, false);
        RectTransform rawMapRect = rawMapObject.GetComponent<RectTransform>();
        rawMapRect.anchorMin = Vector2.zero;
        rawMapRect.anchorMax = Vector2.one;
        rawMapRect.offsetMin = Vector2.zero;
        rawMapRect.offsetMax = Vector2.zero;
        RawImage rawMap = rawMapObject.GetComponent<RawImage>();
        rawMap.raycastTarget = false;
        minimapTexture = new RenderTexture(256, 256, 16, RenderTextureFormat.ARGB32);
        minimapTexture.name = "Parcel Panic City Map";
        minimapTexture.Create();
        rawMap.texture = minimapTexture;
        GameObject cameraObject = new GameObject("City Map Camera", typeof(Camera));
        cameraObject.transform.SetParent(transform, false);
        cameraObject.transform.position = new Vector3(0f, 150f, 0f);
        cameraObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        minimapCamera = cameraObject.GetComponent<Camera>();
        minimapCamera.enabled = true;
        minimapCamera.clearFlags = CameraClearFlags.SolidColor;
        minimapCamera.backgroundColor = new Color(0.61f, 0.79f, 0.86f);
        minimapCamera.orthographic = true;
        minimapCamera.orthographicSize = 73f;
        minimapCamera.nearClipPlane = 0.1f;
        minimapCamera.farClipPlane = 300f;
        minimapCamera.cullingMask = ~(1 << 2);
        minimapCamera.allowHDR = false;
        minimapCamera.allowMSAA = false;
        minimapCamera.useOcclusionCulling = false;
        minimapCamera.targetTexture = minimapTexture;
        minimapRect = mapMaskRect;
        routeLineRect = CreateMapIcon("Route Line", mapMaskObject.transform, new Color(0.18f, 0.88f, 0.98f, 0.88f), new Vector2(10f, 3f), out routeLineImage);
        playerMapIcon = CreateMapIcon("Courier Map Marker", mapMaskObject.transform, new Color(0.11f, 0.88f, 1f), new Vector2(17f, 20f), out Image playerMarkerImage);
        courierArrowSprite = CreateArrowSprite(64);
        playerMarkerImage.sprite = courierArrowSprite;
        pickupMapIcon = CreateMapIcon("Pickup Map Marker", mapMaskObject.transform, new Color(1f, 0.75f, 0.13f), new Vector2(14f, 14f), out _);
        deliveryMapIcon = CreateMapIcon("Delivery Map Marker", mapMaskObject.transform, new Color(0.73f, 0.43f, 1f), new Vector2(14f, 14f), out _);
        playerMapIcon.SetAsLastSibling();
        pickupMapIcon.SetAsLastSibling();
        deliveryMapIcon.SetAsLastSibling();
    }

    private RectTransform CreateMapIcon(string name, Transform parent, Color color, Vector2 size, out Image image)
    {
        GameObject icon = new GameObject(name, typeof(RectTransform), typeof(Image));
        icon.transform.SetParent(parent, false);
        RectTransform rect = icon.GetComponent<RectTransform>();
        rect.anchorMin = new Vector2(0.5f, 0.5f);
        rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = Vector2.zero;
        rect.sizeDelta = size;
        image = icon.GetComponent<Image>();
        image.sprite = circularSprite;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static Sprite CreateArrowSprite(int resolution)
    {
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.name = "Parcel Panic Arrow UI";
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[resolution * resolution];
        Vector2 tip = new Vector2(resolution * 0.5f, resolution * 0.92f);
        Vector2 left = new Vector2(resolution * 0.17f, resolution * 0.12f);
        Vector2 right = new Vector2(resolution * 0.83f, resolution * 0.12f);
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                Vector2 point = new Vector2(x + 0.5f, y + 0.5f);
                bool inside = Cross(left - point, tip - point) <= 0f && Cross(tip - point, right - point) <= 0f && Cross(right - point, left - point) <= 0f;
                pixels[y * resolution + x] = inside ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
    }

    private static Sprite CreateStarSprite(int resolution)
    {
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.name = "Parcel Panic Star UI";
        texture.filterMode = FilterMode.Bilinear;
        Vector2[] corners = new Vector2[10];
        Vector2 centre = new Vector2(resolution * 0.5f, resolution * 0.47f);
        for (int i = 0; i < corners.Length; i++)
        {
            float angle = (90f + i * 36f) * Mathf.Deg2Rad;
            float radius = resolution * (i % 2 == 0 ? 0.49f : 0.20f);
            corners[i] = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }
        Color[] pixels = new Color[resolution * resolution];
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                // 4 samples in each pixel, for soft edges
                int inside = 0;
                for (int sample = 0; sample < 4; sample++)
                {
                    Vector2 point = new Vector2(x + 0.25f + (sample % 2) * 0.5f, y + 0.25f + (sample / 2) * 0.5f);
                    bool hit = false;
                    for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
                        if ((corners[i].y > point.y) != (corners[j].y > point.y)
                            && point.x < (corners[j].x - corners[i].x) * (point.y - corners[i].y) / (corners[j].y - corners[i].y) + corners[i].x)
                            hit = !hit;
                    if (hit)
                        inside++;
                }
                pixels[y * resolution + x] = new Color(1f, 1f, 1f, inside / 4f);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
    }

    private static Sprite CreateCircleSprite(int resolution)
    {
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.name = "Parcel Panic Circle UI";
        texture.filterMode = FilterMode.Bilinear;
        Color[] pixels = new Color[resolution * resolution];
        float radius = resolution * 0.5f - 1f;
        Vector2 centre = new Vector2(radius + 1f, radius + 1f);
        for (int y = 0; y < resolution; y++)
            for (int x = 0; x < resolution; x++)
            {
                float distance = Vector2.Distance(new Vector2(x, y), centre);
                pixels[y * resolution + x] = distance <= radius ? Color.white : new Color(1f, 1f, 1f, 0f);
            }
        texture.SetPixels(pixels);
        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, resolution, resolution), new Vector2(0.5f, 0.5f), resolution);
    }

    private GameObject CreateOverlay(string title, string body, string firstButton, Action firstAction, string secondButton, Action secondAction, float cardHeight, out TMP_Text bodyText)
    {
        GameObject overlay = new GameObject(title + " Overlay", typeof(RectTransform), typeof(Image));
        overlay.transform.SetParent(presentationCanvas.transform, false);
        RectTransform overlayRect = overlay.GetComponent<RectTransform>();
        overlayRect.anchorMin = Vector2.zero;
        overlayRect.anchorMax = Vector2.one;
        overlayRect.offsetMin = Vector2.zero;
        overlayRect.offsetMax = Vector2.zero;
        overlay.GetComponent<Image>().color = new Color(0.035f, 0.045f, 0.12f, 0.72f);
        RectTransform card = CreateCard(title + " Panel", overlay.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(750f, cardHeight), new Vector2(0.5f, 0.5f));
        card.GetComponent<Image>().color = new Color(0.10f, 0.12f, 0.25f, 0.97f);
        TMP_Text titleText = CreateLabel(title, card, new Vector2(0.07f, 0.78f), new Vector2(0.93f, 0.96f), 40f, TextAlignmentOptions.Center, new Color(1f, 0.72f, 0.15f));
        titleText.fontStyle = FontStyles.Bold;
        bodyText = CreateLabel(body, card, new Vector2(0.08f, 0.25f), new Vector2(0.92f, 0.75f), 21f, TextAlignmentOptions.Center, new Color(0.93f, 0.95f, 1f));
        bodyText.textWrappingMode = TextWrappingModes.Normal;
        if (string.IsNullOrEmpty(secondButton))
        {
            CreateButton(firstButton, card, new Vector2(0.23f, 0.06f), new Vector2(0.77f, 0.19f), new Color(0.49f, 0.26f, 0.86f), firstAction);
        }
        else
        {
            CreateButton(firstButton, card, new Vector2(0.08f, 0.06f), new Vector2(0.47f, 0.19f), new Color(0.49f, 0.26f, 0.86f), firstAction);
            CreateButton(secondButton, card, new Vector2(0.53f, 0.06f), new Vector2(0.92f, 0.19f), new Color(0.08f, 0.60f, 0.82f), secondAction);
        }
        overlay.SetActive(false);
        return overlay;
    }

    private TMP_Text CreateButton(string label, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color, Action action)
    {
        GameObject buttonObject = new GameObject(label + " Button", typeof(RectTransform), typeof(Image), typeof(Button));
        buttonObject.transform.SetParent(parent, false);
        RectTransform rect = buttonObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = buttonObject.GetComponent<Image>();
        image.color = color;
        Button button = buttonObject.GetComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => action());
        ColorBlock colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Color.white, 0.22f);
        colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        TMP_Text text = CreateLabel(label, buttonObject.transform, Vector2.zero, Vector2.one, 22f, TextAlignmentOptions.Center, Color.white);
        text.fontStyle = FontStyles.Bold;
        return text;
    }

    private RectTransform CreateCard(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 anchoredPosition, Vector2 size, Vector2 pivot)
    {
        GameObject card = new GameObject(name, typeof(RectTransform), typeof(Image));
        card.transform.SetParent(parent, false);
        RectTransform rect = card.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.anchoredPosition = anchoredPosition;
        rect.sizeDelta = size;
        rect.pivot = pivot;
        card.GetComponent<Image>().color = new Color(0.07f, 0.09f, 0.19f, 0.88f);
        return rect;
    }

    private TMP_Text CreateLabel(string text, Transform parent, Vector2 anchorMin, Vector2 anchorMax, float fontSize, TextAlignmentOptions alignment, Color color)
    {
        GameObject labelObject = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
        labelObject.transform.SetParent(parent, false);
        RectTransform rect = labelObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        TMP_Text label = labelObject.GetComponent<TMP_Text>();
        label.text = text;
        label.fontSize = fontSize;
        label.color = color;
        label.alignment = alignment;
        label.textWrappingMode = TextWrappingModes.Normal;
        label.raycastTarget = false;
        label.outlineWidth = 0.12f;
        label.outlineColor = new Color(0.04f, 0.06f, 0.14f, 0.85f);
        return label;
    }

    private void ShowOverlay(GameObject selected)
    {
        GameObject[] overlays = { menuOverlay, helpOverlay, pauseOverlay, resultsOverlay, settingsOverlay, shopOverlay };
        for (int i = 0; i < overlays.Length; i++)
            if (overlays[i] != null)
                overlays[i].SetActive(overlays[i] == selected);
        if (selected != null && toastCard != null)
            toastCard.SetActive(false);
    }

    private void ShowMenu()
    {
        state = RoundState.Menu;
        Time.timeScale = 0f;
        sound.SetMusicQuiet(false);
        SetControlsEnabled(false);
        if (menuBody != null)
            menuBody.text = MenuText();
        ShowOverlay(menuOverlay);
    }

    private string MenuText()
    {
        return "A LOW-POLY ARCADE DELIVERY DASH\n\nPick up the yellow parcel, find the purple destination and beat the two-minute timer. Chain fast deliveries for a higher combo.\n\nLOCAL BEST  " + bestScore.ToString("0000") + "     COINS  " + CourierOutfits.Coins;
    }

    private string PauseText()
    {
        return "Take a breath. Your timer and traffic are stopped.\n\nDeliveries  " + deliveries + "    Score  " + score.ToString("0000");
    }

    private void ShowHelp()
    {
        ShowOverlay(helpOverlay);
    }

    private void ChangeOutfit()
    {
        if (courierOutfits == null)
            return;
        string before = courierOutfits.CurrentName;
        string outfit = courierOutfits.Next();
        ShowToast(outfit == before ? "BUY MORE OUTFITS IN THE OUTFIT SHOP" : "OUTFIT  •  " + outfit, new Color(1f, 0.62f, 0.25f));
    }

    private void BuildShop()
    {
        shopOverlay = CreateOverlay("OUTFIT SHOP", "", "BACK", ShowMenu, null, null, 620f, out TMP_Text body);
        body.gameObject.SetActive(false);
        Transform card = shopOverlay.transform.Find("OUTFIT SHOP Panel");
        shopCoinsLabel = CreateLabel("", card, new Vector2(0.07f, 0.69f), new Vector2(0.93f, 0.78f), 28f, TextAlignmentOptions.Center, new Color(1f, 0.81f, 0.27f));
        int count = courierOutfits != null ? courierOutfits.Count : 0;
        shopButtonLabels = new TMP_Text[count];
        for (int i = 0; i < count; i++)
        {
            int index = i;
            float y = 0.55f - i * 0.12f;
            TMP_Text nameLabel = CreateLabel(courierOutfits.NameOf(i), card, new Vector2(0.07f, y), new Vector2(0.48f, y + 0.10f), 24f, TextAlignmentOptions.Left, Color.white);
            nameLabel.fontStyle = FontStyles.Bold;
            int price = courierOutfits.PriceOf(i);
            CreateLabel(price == 0 ? "FREE" : price + " COINS", card, new Vector2(0.48f, y), new Vector2(0.66f, y + 0.10f), 22f, TextAlignmentOptions.Center, new Color(1f, 0.81f, 0.27f));
            shopButtonLabels[i] = CreateButton("", card, new Vector2(0.68f, y + 0.01f), new Vector2(0.93f, y + 0.09f), ShopColor, () => ShopButton(index));
        }
        shopMessageLabel = CreateLabel("", card, new Vector2(0.07f, 0.20f), new Vector2(0.93f, 0.27f), 20f, TextAlignmentOptions.Center, new Color(0.93f, 0.95f, 1f));
    }

    private void ShowShop()
    {
        if (shopMessageLabel != null)
            shopMessageLabel.text = "Each delivery gives " + CoinsPerDelivery + " coins.";
        RefreshShop();
        ShowOverlay(shopOverlay);
    }

    private void ShopButton(int index)
    {
        if (courierOutfits == null)
            return;
        string name = courierOutfits.NameOf(index);
        if (courierOutfits.Owns(index))
        {
            courierOutfits.Wear(index);
            shopMessageLabel.text = "YOU ARE WEARING " + name;
        }
        else if (courierOutfits.Buy(index))
        {
            sound.PlayDelivery();
            shopMessageLabel.text = "YOU BOUGHT " + name + "!";
        }
        else
        {
            shopMessageLabel.text = "NOT ENOUGH COINS  •  YOU NEED " + (courierOutfits.PriceOf(index) - CourierOutfits.Coins) + " MORE";
        }
        RefreshShop();
    }

    private void RefreshShop()
    {
        if (shopCoinsLabel != null)
            shopCoinsLabel.text = "YOUR COINS  " + CourierOutfits.Coins;
        if (shopButtonLabels == null || courierOutfits == null)
            return;
        for (int i = 0; i < shopButtonLabels.Length; i++)
        {
            bool wearing = courierOutfits.Current == i;
            bool owned = courierOutfits.Owns(i);
            shopButtonLabels[i].text = wearing ? "WEARING" : owned ? "WEAR" : "BUY";
            SetButtonColor(shopButtonLabels[i], wearing ? new Color(0.55f, 0.60f, 0.72f) : owned ? SettingsColor : ShopColor);
        }
    }

    private static void SetButtonColor(TMP_Text label, Color color)
    {
        Button button = label.GetComponentInParent<Button>();
        if (button == null)
            return;
        button.targetGraphic.color = color;
        ColorBlock colors = button.colors;
        colors.normalColor = color;
        colors.highlightedColor = Color.Lerp(color, Color.white, 0.22f);
        colors.pressedColor = Color.Lerp(color, Color.black, 0.2f);
        colors.selectedColor = colors.highlightedColor;
        button.colors = colors;
        button.targetGraphic.CrossFadeColor(color, 0f, true, true);   // show the new colour straight away
    }

    private void ToggleMute()
    {
        bool muted = sound.ToggleMute();
        if (muteButtonLabel != null)
            muteButtonLabel.text = MuteButtonText();
        if (state == RoundState.Playing)
            ShowToast(muted ? "SOUND OFF  •  PRESS M TO TURN IT ON" : "SOUND ON", new Color(0.45f, 0.95f, 0.80f));
    }

    private string MuteButtonText()
    {
        return sound.Muted ? "SOUND:  OFF" : "SOUND:  ON";
    }

    private void ShowSettings(GameObject returnTo)
    {
        settingsReturn = returnTo;
        if (muteButtonLabel != null)
            muteButtonLabel.text = MuteButtonText();
        ShowOverlay(settingsOverlay);
    }

    private void CloseSettings()
    {
        sound.SaveSettings();
        ShowOverlay(settingsReturn != null ? settingsReturn : menuOverlay);
    }

    private void BuildSettings()
    {
        settingsOverlay = CreateOverlay("SETTINGS", "", "BACK", CloseSettings, null, null, 560f, out TMP_Text body);
        body.gameObject.SetActive(false);
        Transform card = settingsOverlay.transform.Find("SETTINGS Panel");
        AddVolumeRow(card, "MUSIC", 0.60f, sound.MusicVolume, sound.SetMusicVolume);
        AddVolumeRow(card, "EFFECTS", 0.44f, sound.EffectsVolume, sound.SetEffectsVolume);
        muteButtonLabel = CreateButton(MuteButtonText(), card, new Vector2(0.23f, 0.25f), new Vector2(0.77f, 0.37f), SettingsColor, ToggleMute);
    }

    private void AddVolumeRow(Transform card, string title, float y, float value, Action<float> onChange)
    {
        TMP_Text titleLabel = CreateLabel(title, card, new Vector2(0.07f, y), new Vector2(0.30f, y + 0.10f), 24f, TextAlignmentOptions.Left, Color.white);
        titleLabel.fontStyle = FontStyles.Bold;
        TMP_Text percent = CreateLabel(Percent(value), card, new Vector2(0.80f, y), new Vector2(0.93f, y + 0.10f), 24f, TextAlignmentOptions.Right, new Color(1f, 0.81f, 0.27f));
        CreateSlider(card, new Vector2(0.31f, y + 0.015f), new Vector2(0.78f, y + 0.085f), value, newValue =>
        {
            percent.text = Percent(newValue);
            onChange(newValue);
        });
    }

    private static string Percent(float value)
    {
        return Mathf.RoundToInt(value * 100f) + "%";
    }

    private Slider CreateSlider(Transform parent, Vector2 anchorMin, Vector2 anchorMax, float value, Action<float> onChange)
    {
        GameObject sliderObject = new GameObject("Slider", typeof(RectTransform), typeof(Slider));
        sliderObject.transform.SetParent(parent, false);
        RectTransform rect = sliderObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;

        Image track = StretchedImage("Track", sliderObject.transform, new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), new Color(0.04f, 0.05f, 0.13f, 1f));
        track.raycastTarget = true;   // click anywhere on the track to jump there
        RectTransform fillArea = StretchedImage("Fill Area", sliderObject.transform, new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), Color.clear).rectTransform;
        RectTransform fill = StretchedImage("Fill", fillArea, Vector2.zero, Vector2.one, new Color(1f, 0.72f, 0.15f)).rectTransform;
        RectTransform handleArea = StretchedImage("Handle Slide Area", sliderObject.transform, Vector2.zero, Vector2.one, Color.clear).rectTransform;
        float handleSize = rect.rect.height > 1f ? rect.rect.height : 38f;
        handleArea.offsetMin = new Vector2(handleSize * 0.5f, 0f);
        handleArea.offsetMax = new Vector2(-handleSize * 0.5f, 0f);
        Image handle = StretchedImage("Handle", handleArea, Vector2.zero, Vector2.one, Color.white);
        handle.sprite = circularSprite;
        handle.preserveAspect = true;
        handle.raycastTarget = true;
        handle.rectTransform.sizeDelta = new Vector2(handleSize, 0f);

        Slider slider = sliderObject.GetComponent<Slider>();
        slider.fillRect = fill;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.SetValueWithoutNotify(value);
        slider.onValueChanged.AddListener(newValue => onChange(newValue));
        return slider;
    }

    private static Image StretchedImage(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Color color)
    {
        GameObject imageObject = new GameObject(name, typeof(RectTransform), typeof(Image));
        imageObject.transform.SetParent(parent, false);
        RectTransform rect = imageObject.GetComponent<RectTransform>();
        rect.anchorMin = anchorMin;
        rect.anchorMax = anchorMax;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        Image image = imageObject.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private void ShowToast(string message, Color color)
    {
        if (toastLabel == null)
            return;
        toastLabel.text = message;
        toastLabel.color = color;
        toastCard.SetActive(true);
        toastUntil = Time.unscaledTime + 2.25f;
    }

    private void UpdateHud()
    {
        if (timerLabel != null)
            timerLabel.text = "TIME  " + FormatTime(timeRemaining);
        if (scoreLabel != null)
            scoreLabel.text = "SCORE  " + score.ToString("0000");
        if (comboLabel != null)
            comboLabel.text = "COMBO  x" + combo;
        if (objectiveLabel != null)
        {
            Vector3 target = hasParcel && deliveryPoint != null ? deliveryPoint.transform.position : pickupPoint != null ? pickupPoint.transform.position : Vector3.zero;
            float distance = courier != null ? Vector3.Distance(courier.position, target) : 0f;
            objectiveLabel.text = hasParcel ? "DELIVER TO THE PURPLE MARKER\n" + Mathf.RoundToInt(distance) + "m AWAY" : "PICK UP THE YELLOW PARCEL\n" + Mathf.RoundToInt(distance) + "m AWAY";
        }
        if (abilityLabel != null)
        {
            string trafficText = trafficCooldown > 0f ? Mathf.CeilToInt(trafficCooldown) + "s" : "READY";
            abilityLabel.text = "TURBO " + boostCharges + "  •  E     TRAFFIC STOP  •  F " + trafficText;
        }
        if (timerImage != null)
            timerImage.color = timeRemaining <= 20f ? new Color(0.50f, 0.08f, 0.13f, 0.94f) : new Color(0.07f, 0.09f, 0.19f, 0.88f);
        UpdateMinimap();
    }

    private void UpdateMinimap()
    {
        if (minimapCamera == null || minimapRect == null || courier == null)
            return;
        Vector3 target = hasParcel && deliveryPoint != null ? deliveryPoint.transform.position : pickupPoint != null ? pickupPoint.transform.position : courier.position;
        Vector2 playerPosition = MapPoint(courier.position + Vector3.up, minimapRect.rect.size);
        Vector2 targetPosition = MapPoint(target, minimapRect.rect.size);
        if (playerMapIcon != null)
        {
            playerMapIcon.anchoredPosition = playerPosition;
            playerMapIcon.localRotation = Quaternion.Euler(0f, 0f, -courier.eulerAngles.y);
        }
        if (pickupMapIcon != null)
        {
            pickupMapIcon.gameObject.SetActive(!hasParcel);
            pickupMapIcon.anchoredPosition = targetPosition;
        }
        if (deliveryMapIcon != null)
        {
            deliveryMapIcon.gameObject.SetActive(hasParcel);
            deliveryMapIcon.anchoredPosition = targetPosition;
        }
        if (routeLineRect != null)
        {
            Vector2 delta = targetPosition - playerPosition;
            routeLineRect.anchoredPosition = (playerPosition + targetPosition) * 0.5f;
            routeLineRect.sizeDelta = new Vector2(delta.magnitude, 3f);
            routeLineRect.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }

    private Vector2 MapPoint(Vector3 position, Vector2 mapSize)
    {
        Vector3 viewport = minimapCamera.WorldToViewportPoint(position);
        Vector2 point = new Vector2((viewport.x - 0.5f) * mapSize.x, (viewport.y - 0.5f) * mapSize.y);
        return Vector2.ClampMagnitude(point, mapSize.x * 0.47f);
    }

    private static string FormatTime(float value)
    {
        int seconds = Mathf.CeilToInt(Mathf.Max(0f, value));
        return (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
    }

    private Material MakeMaterial(string name, Color color)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Lit");
        Material material = new Material(shader) { name = name, color = color };
        if (material.HasProperty("_Glossiness"))
            material.SetFloat("_Glossiness", 0.16f);
        if (material.HasProperty("_Metallic"))
            material.SetFloat("_Metallic", 0.03f);
        return material;
    }

    private static RectTransform CreateStretchRect(string name, Transform parent)
    {
        GameObject item = new GameObject(name, typeof(RectTransform));
        item.transform.SetParent(parent, false);
        RectTransform rect = item.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        return rect;
    }
}
