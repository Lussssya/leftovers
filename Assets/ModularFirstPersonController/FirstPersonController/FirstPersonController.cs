using UnityEngine;
using Leftovers;

[RequireComponent(typeof(Rigidbody), typeof(CapsuleCollider))]
[DefaultExecutionOrder(-50)]
public class FirstPersonController : MonoBehaviour
{
    public Camera playerCamera;
    public Transform joint;
    public float fov = 66f;
    public bool invertCamera;
    public bool cameraCanMove = true;
    public float mouseSensitivity = 2f;
    public float maxLookAngle = 75f;
    public bool playerCanMove = true;
    public float walkSpeed = 3f;
    public float maxVelocityChange = 20f;
    public bool enableSprint = true;
    public KeyCode sprintKey = KeyCode.LeftShift;
    public float sprintSpeed = 4.5f;
    public bool enableJump;
    public KeyCode jumpKey = KeyCode.Space;
    public float jumpPower = 4f;
    public bool enableCrouch = true;
    public bool holdToCrouch = true;
    public KeyCode crouchKey = KeyCode.LeftControl;
    public float crouchHeight = .6f;
    public float speedReduction = .5f;
    public bool crosshair = true;
    public bool enableHeadBob = true;
    public float bobSpeed = 8f;
    public Vector3 bobAmount = new Vector3(0f,.018f,0f);
    [SerializeField] AudioSource footstepSource;
    [SerializeField] AudioClip footstepClip;
    [SerializeField] float stepDistance = 1.4f;
    [SerializeField] [Range(0f, 1f)] float footstepVolume = 0.15f;
    [SerializeField] [Min(0f)] float footstepClipGain = 1f;
    public bool IsPaused { get; private set; }

    const float AimDotRadius = 4.8f;

    MouseFoodInteractor food;
    Rigidbody rb;
    CapsuleCollider capsule;
    MouseDoorInteractor doors;
    MouseCabinetInteractor cabinets;
    Vector3 jointOriginalPos;
    Vector3 standingCenter;
    Vector2 movement;
    float standingHeight;
    float pitch;
    float timer;
    float previousTimeScale = 1f;
    bool pausedByFocusLoss;
    bool isCrouched;
    bool interacting;
    bool sprinting;
    bool jumpRequested;
    bool skipLook = true;
    Vector3 previousStepPosition;
    float distanceSinceStep;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        capsule = GetComponent<CapsuleCollider>();
        if (playerCamera == null) playerCamera = GetComponentInChildren<Camera>();
        if (playerCamera == null) { enabled = false; return; }
        if (joint == null) joint = playerCamera.transform;
        jointOriginalPos = joint.localPosition;
        standingHeight = capsule.height;
        standingCenter = capsule.center;
        doors = playerCamera.GetComponent<MouseDoorInteractor>();
        cabinets = playerCamera.GetComponent<MouseCabinetInteractor>();
        food = playerCamera.GetComponent<MouseFoodInteractor>();
        if (crosshair)
        {
            if (doors != null) doors.useCenterAim = true;
            if (cabinets != null) cabinets.useCenterAim = true;
            if (food != null) food.useCenterAim = true;
        }

        playerCamera.fieldOfView = fov;
        pitch = playerCamera.transform.localEulerAngles.x;
        if (pitch > 180f) pitch -= 360f;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        previousStepPosition = transform.position;
    }

    void Start()
    {
        SetPaused(!Application.isFocused);
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) SetPaused(!IsPaused);
        if (IsPaused || Time.timeScale == 0f) return;


        interacting = (doors != null && doors.Held != null) || (cabinets != null && cabinets.Held != null);
        UnityEngine.Cursor.lockState = CursorLockMode.Locked;
        UnityEngine.Cursor.visible = false;

        bool holdingDrawer = cabinets != null && cabinets.Held != null && cabinets.Held.slidesOut;
        if (cameraCanMove && !skipLook && !holdingDrawer && (doors == null || !doors.HoldingMicrowave))
        {
            ApplyMouseLook(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
        }

        skipLook = false;
        movement = Vector2.zero;
        if (playerCanMove && !interacting)
            movement = Vector2.ClampMagnitude(new Vector2(Input.GetAxisRaw("Horizontal"),Input.GetAxisRaw("Vertical")),1f);
        sprinting = enableSprint && !interacting && Input.GetKey(sprintKey);

        bool crouch = false;
        if (enableCrouch)
        {
            if (holdToCrouch) crouch = Input.GetKey(crouchKey);
            else
            {
                crouch = isCrouched;
                if (Input.GetKeyDown(crouchKey)) crouch = !crouch;
            }
        }
        if (!interacting) SetCrouched(crouch);
        if (enableJump && !interacting && Input.GetKeyDown(jumpKey)) jumpRequested = true;
    }

    void ApplyMouseLook(float horizontal, float vertical)
    {
        bool mouseMoved = horizontal != 0f || vertical != 0f;
        if (cabinets != null && cabinets.IsFollowingDrawer)
        {
            if (!mouseMoved)
            {
                return;
            }

            cabinets.StopFollowingDrawer();
        }

        if (mouseMoved && doors != null)
        {
            doors.StopFollowingMicrowave();
        }

        if (invertCamera) vertical = -vertical;
        pitch = Mathf.Clamp(pitch - vertical * mouseSensitivity, -maxLookAngle, maxLookAngle);
        transform.Rotate(0f, horizontal * mouseSensitivity, 0f);
        playerCamera.transform.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void FixedUpdate()
    {
        if (IsPaused || Time.timeScale == 0f) return;
        if ((doors != null && doors.Held != null) || (cabinets != null && cabinets.Held != null))
        {
            rb.velocity = new Vector3(0f, rb.velocity.y, 0f);
            jumpRequested = false;
            return;
        }
        float speed = walkSpeed;
        if (sprinting) speed = sprintSpeed;
        if (isCrouched) speed = walkSpeed * speedReduction;
        Vector3 target = (transform.right * movement.x + transform.forward * movement.y) * speed;
        Vector3 current = new Vector3(rb.velocity.x,0f,rb.velocity.z);
        Vector3 change = Vector3.ClampMagnitude(target-current,maxVelocityChange * Time.fixedDeltaTime);
        rb.AddForce(change,ForceMode.VelocityChange);
        if (jumpRequested)
        {
            RaycastHit hit;
            if (rb.SweepTest(Vector3.down,out hit,.12f,QueryTriggerInteraction.Ignore))
                rb.AddForce(Vector3.up * jumpPower,ForceMode.VelocityChange);
            jumpRequested = false;
        }
    }

    public void SetCrouched(bool crouch)
    {
        if (crouch == isCrouched) return;
        if (!crouch)
        {
            Vector3 center = transform.TransformPoint(standingCenter);
            float radius = capsule.radius * .95f;
            float half = standingHeight * .5f - capsule.radius;
            Collider[] nearby = Physics.OverlapCapsule(center+Vector3.up*half,center-Vector3.up*half,radius,~0,QueryTriggerInteraction.Ignore);
            foreach (Collider other in nearby)
                if (!other.transform.IsChildOf(transform)) return;
        }
        isCrouched = crouch;
        float height = standingHeight;
        if (crouch) height *= Mathf.Clamp(crouchHeight,.4f,1f);
        capsule.height = height;
        capsule.center = standingCenter - Vector3.up * (standingHeight-height)*.5f;
    }

    void LateUpdate()
    {
        UpdateFootsteps();
        if (IsPaused || Time.timeScale == 0f) return;
        Vector3 position = jointOriginalPos;
        if (isCrouched) position.y -= standingHeight-capsule.height;
        Vector3 walkingVelocity = new Vector3(rb.velocity.x,0f,rb.velocity.z);
        if (enableHeadBob && movement.sqrMagnitude > .01f && walkingVelocity.sqrMagnitude > .04f && !interacting && (food == null || food.Held == null))
        {
            timer += Time.deltaTime * bobSpeed;
            position += new Vector3(Mathf.Cos(timer)*bobAmount.x,Mathf.Sin(timer*2f)*bobAmount.y,0f);
        }
        else timer = 0f;
        joint.localPosition = Vector3.Lerp(joint.localPosition,position,1f-Mathf.Exp(-14f*Time.deltaTime));

        if (cameraCanMove && cabinets != null && cabinets.IsFollowingDrawer)
        {
            AimAtPoint(cabinets.DrawerAimPoint);
        }
    }

    internal void AimAtPoint(Vector3 point)
    {
        if (!isActiveAndEnabled || !cameraCanMove || IsPaused || playerCamera == null)
        {
            return;
        }

        Transform view = playerCamera.transform;
        Vector3 direction = point - view.position;
        if (direction.sqrMagnitude < 0.000001f)
        {
            return;
        }

        float horizontalDistance = new Vector2(direction.x, direction.z).magnitude;
        if (horizontalDistance > 0.001f)
        {
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float yawChange = Mathf.DeltaAngle(view.eulerAngles.y, yaw);
            transform.Rotate(0f, yawChange, 0f, Space.World);
        }

        float targetPitch = -Mathf.Atan2(direction.y, horizontalDistance) * Mathf.Rad2Deg;
        pitch = Mathf.Clamp(targetPitch, -maxLookAngle, maxLookAngle);
        view.localRotation = Quaternion.Euler(pitch, 0f, 0f);
    }

    void OnGUI()
    {
        if (!crosshair || IsPaused || Time.timeScale == 0f || playerCamera == null ||
            Event.current.type != EventType.Repaint)
        {
            return;
        }

        Vector2 center = playerCamera.pixelRect.center;
        center.y = Screen.height - center.y;
        DrawAimDot(center, AimDotRadius + 1f, new Color(0f, 0f, 0f, 0.65f));
        DrawAimDot(center, AimDotRadius, Color.white);
    }

    void DrawAimDot(Vector2 center, float radius, Color color)
    {
        Rect bounds = new Rect(center.x - radius, center.y - radius, radius * 2f, radius * 2f);
        GUI.DrawTexture(bounds, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
    }

    void UpdateFootsteps()
    {
        Vector3 displacement = transform.position - previousStepPosition;
        previousStepPosition = transform.position;
        displacement.y = 0f;
        RaycastHit ground;
        if (IsPaused || Time.timeScale == 0f || interacting ||
            movement.sqrMagnitude < 0.01f || displacement.magnitude > 1f ||
            !rb.SweepTest(Vector3.down, out ground, 0.15f, QueryTriggerInteraction.Ignore))
        {
            distanceSinceStep = 0f;
            return;
        }

        distanceSinceStep += displacement.magnitude;
        if (distanceSinceStep >= Mathf.Max(0.2f, stepDistance))
        {
            distanceSinceStep = 0f;
            if (footstepSource != null && footstepClip != null)
            {
                footstepSource.PlayOneShot(footstepClip, footstepVolume * footstepClipGain);
            }
        }
    }

    public void SetPaused(bool paused)
    {
        pausedByFocusLoss = false;
        if (paused && !IsPaused) { previousTimeScale = Time.timeScale; Time.timeScale = 0f; }
        if (!paused && IsPaused) Time.timeScale = previousTimeScale;
        IsPaused = paused;
        skipLook = true;
        movement = Vector2.zero;
        jumpRequested = false;
        interacting = false;
        UnityEngine.Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        UnityEngine.Cursor.visible = paused;
    }

    void OnApplicationFocus(bool focused)
    {
        if (!focused && !IsPaused && Time.timeScale > 0f)
        {
            SetPaused(true);
            pausedByFocusLoss = true;
        }
        else if (focused && pausedByFocusLoss)
        {
            SetPaused(false);
        }
    }

    void OnDisable()
    {
        if (IsPaused) Time.timeScale = previousTimeScale;
        UnityEngine.Cursor.lockState = CursorLockMode.None;
        UnityEngine.Cursor.visible = true;
    }
}
