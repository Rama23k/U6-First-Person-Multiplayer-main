
using System.Collections;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public class PlayerMovement : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Transform _cameraPoint;
    [SerializeField] private Camera _playerCamera;
    [SerializeField] private CinemachineCamera _playerVCam;
    [SerializeField] private PlayerMovementSettings _settings;

    [Header("Crouch")]
    [SerializeField] private float _crouchHeight = 1.0f;
    [SerializeField] private float _crouchSpeedMultiplier = 0.5f;
    [SerializeField] private float _crouchTransitionSpeed = 6f;
    [SerializeField] private float _cameraCrouchDrop = 0.6f;
    [SerializeField] private LayerMask _ceilingMask = ~0;

    [Header("Robot Flight")]
    [SerializeField] private bool _canFly = false;
    [SerializeField] private float _flightLiftSpeed = 5f;
    [SerializeField] private float _flightRiseDecel = 8f;
    [SerializeField] private float _flightHoverTime = 0.4f;
    [SerializeField] private float _flightDescendSpeed = 1.5f;
    [SerializeField] private float _flightDescendSmooth = 3f;

    private enum FlightState
    {
        None,
        Rising,
        Hovering,
        Descending
    }

    private FlightState _flightState = FlightState.None;
    private float _hoverTimer;

    private CharacterController _cc;
    private PlayerInteraction _interaction;
    private PlayerInput _playerInput;

    private InputAction _moveAction;
    private InputAction _lookAction;
    private InputAction _jumpAction;
    private InputAction _sprintAction;
    private InputAction _slamAction;
    private InputAction _crouchAction;
    private InputAction _flyAction;

    private Vector3 _horizontalVelocity;
    private float _verticalVelocity;
    private float _cameraPitch;

    private bool _isPlaying;
    private bool _slamming;
    private bool _isCrouching;

    // New: locks movement and camera during Robot activation.
    private bool _activationLocked;

    private float _coyoteTimer;
    private float _jumpBufferTimer;

    private float _standHeight;
    private float _bottomOffset;
    private float _standCameraY;

    private Vector3 _cameraPointBaseLocalPosition;

    public Ray InteractRay { get; private set; }

    public float InteractRange =>
        _settings != null ? _settings.interactRange : 5f;

    public bool IsCrouching => _isCrouching;
    public bool IsFlying => _flightState != FlightState.None;

    // New: called by RobotActivationSequence.
    public void SetActivationLocked(bool locked)
    {
        _activationLocked = locked;

        if (locked)
        {
            _horizontalVelocity = Vector3.zero;
            _verticalVelocity = 0f;

            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;

            _slamming = false;
        }
    }

    private void Awake()
    {
        _cc = GetComponent<CharacterController>();
        _interaction = GetComponent<PlayerInteraction>();
        _playerInput = GetComponent<PlayerInput>();

        if (_cc == null)
        {
            Debug.LogError(
                "PlayerMovement needs a CharacterController.",
                this
            );

            enabled = false;
            return;
        }

        if (_cameraPoint == null)
            _cameraPoint = transform.Find("CameraPoint");

        if (_cameraPoint == null)
        {
            Debug.LogError(
                "Assign CameraPoint in the Inspector.",
                this
            );

            enabled = false;
            return;
        }

        if (_playerCamera == null)
            _playerCamera = _cameraPoint.GetComponent<Camera>();

        if (_playerVCam == null)
            _playerVCam = _cameraPoint.GetComponent<CinemachineCamera>();

        _standHeight = _cc.height;
        _bottomOffset = _cc.center.y - _cc.height * 0.5f;

        _cameraPointBaseLocalPosition = _cameraPoint.localPosition;
        _standCameraY = _cameraPointBaseLocalPosition.y;
    }

    public void ResetMotionForRespawn()
    {
        _horizontalVelocity=Vector3.zero;_verticalVelocity=0;_coyoteTimer=0;_jumpBufferTimer=0;
        _slamming=false;_flightState=FlightState.None;_hoverTimer=0;_isCrouching=false;_cameraPitch=0;
        if(_cc!=null){_cc.height=_standHeight;var c=_cc.center;c.y=_bottomOffset+_standHeight*0.5f;_cc.center=c;}
        if(_cameraPoint!=null){_cameraPoint.localPosition=_cameraPointBaseLocalPosition;_cameraPoint.localRotation=Quaternion.identity;}
    }
    public void ResumeAfterRespawn()
    {
        if(!_isPlaying) { StartPlaying(); return; }
        EnableActions();
        Cursor.lockState=CursorLockMode.Locked;Cursor.visible=false;
    }
    public void StartPlaying()
    {
        EnableActions();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        StartCoroutine(BlendToPlayerCamera());
    }

    private void EnableActions()
    {
        if (_playerInput == null)
        {
            Debug.LogError("PlayerInput is missing.", this);
            return;
        }

        _moveAction = _playerInput.actions.FindAction("Move");
        _lookAction = _playerInput.actions.FindAction("Look");
        _jumpAction = _playerInput.actions.FindAction("Jump");
        _sprintAction = _playerInput.actions.FindAction("Sprint");
        _slamAction = _playerInput.actions.FindAction("Slam");
        _crouchAction = _playerInput.actions.FindAction("Crouch");
        _flyAction = _playerInput.actions.FindAction("Fly");

        _moveAction?.Enable();
        _lookAction?.Enable();
        _jumpAction?.Enable();
        _sprintAction?.Enable();
        _slamAction?.Enable();
        _crouchAction?.Enable();
        _flyAction?.Enable();
    }

    private IEnumerator BlendToPlayerCamera()
    {
        Camera mainCam = Camera.main;

        CinemachineBrain brain = mainCam != null
            ? mainCam.GetComponent<CinemachineBrain>()
            : null;

        if (_playerVCam != null)
            _playerVCam.enabled = true;

        yield return null;

        if (brain != null)
        {
            float elapsed = 0f;

            while (brain.IsBlending && elapsed < 5f)
            {
                elapsed += Time.deltaTime;
                yield return null;
            }

            brain.enabled = false;
        }

        if (mainCam != null)
        {
            mainCam.enabled = false;

            if (mainCam.TryGetComponent<AudioListener>(
                out AudioListener mainListener))
            {
                mainListener.enabled = false;
            }
        }

        if (_playerCamera != null)
        {
            int fpvLayer = LayerMask.NameToLayer("FPV Cull");

            if (fpvLayer != -1)
                _playerCamera.cullingMask &= ~(1 << fpvLayer);

            _playerCamera.nearClipPlane = 0.1f;

            if (_playerCamera.TryGetComponent<
                UniversalAdditionalCameraData>(out var urpData))
            {
                urpData.renderPostProcessing = true;
            }

            _playerCamera.enabled = true;

            if (_playerCamera.TryGetComponent<AudioListener>(
                out AudioListener listener))
            {
                listener.enabled = true;
            }
        }

        _isPlaying = true;
    }

    private void Update()
    {
        if (!_isPlaying)
            return;

        if (PauseUI.IsPaused)
            return;

        // New: freeze Robot movement and camera during activation.
        if (_activationLocked)
        {
            InteractRay = new Ray(
                _cameraPoint.position,
                _cameraPoint.forward
            );

            return;
        }

        bool puzzleActive = ArrowCodePuzzle.IsSolving;

        if (!puzzleActive)
            HandleLook();

        InteractRay = new Ray(
            _cameraPoint.position,
            _cameraPoint.forward
        );

        HandleMovement(puzzleActive);
    }

    private void HandleLook()
    {
        if (_lookAction == null || _settings == null)
            return;

        if (_interaction != null && _interaction.IsRotatingItem)
            return;

        Vector2 delta =
            _lookAction.ReadValue<Vector2>()
            * _settings.lookSensitivity
            * GameSettings.MouseSensitivity;

        transform.Rotate(0f, delta.x, 0f);

        _cameraPitch = Mathf.Clamp(
            _cameraPitch - delta.y,
            -80f,
            80f
        );

        _cameraPoint.localEulerAngles =
            new Vector3(_cameraPitch, 0f, 0f);
    }

    private void HandleMovement(bool frozen)
    {
        if (_moveAction == null || _settings == null)
            return;

        bool grounded = _cc.isGrounded;

        if (frozen)
        {
            _horizontalVelocity = Vector3.zero;
            _jumpBufferTimer = 0f;
            _coyoteTimer = 0f;
        }
        else
        {
            HandleCrouch();
            UpdateJumpTimers(grounded);
        }

        float speed = _isCrouching
            ? _settings.walkSpeed * _crouchSpeedMultiplier
            : (_sprintAction != null && _sprintAction.IsPressed())
                ? _settings.sprintSpeed
                : _settings.walkSpeed;

        Vector3 inputDir = frozen
            ? Vector3.zero
            : ReadMoveInput();

        bool canJump = !frozen && _coyoteTimer > 0f;
        bool wantsJump = !frozen && _jumpBufferTimer > 0f;

        if (!frozen)
        {
            HandleJump(canJump, wantsJump);
            HandleSlam(grounded);

            HandleHorizontalMovement(
                grounded || IsFlying,
                wantsJump,
                inputDir,
                speed
            );
        }

        if (!HandleFlight(grounded, frozen))
            HandleGravity(grounded);

        _cc.Move(
            (_horizontalVelocity + Vector3.up * _verticalVelocity)
            * Time.deltaTime
        );
    }

    private Vector3 ReadMoveInput()
    {
        Vector2 input = _moveAction.ReadValue<Vector2>();

        return (
            transform.right * input.x +
            transform.forward * input.y
        ).normalized;
    }

    private void HandleCrouch()
    {
        bool wantsCrouch =
            _crouchAction != null && _crouchAction.IsPressed();

        if (IsFlying)
            wantsCrouch = false;

        if (wantsCrouch)
            _isCrouching = true;
        else if (_isCrouching && CanStandUp())
            _isCrouching = false;

        float targetHeight = _isCrouching
            ? _crouchHeight
            : _standHeight;

        float height = Mathf.MoveTowards(
            _cc.height,
            targetHeight,
            _crouchTransitionSpeed * Time.deltaTime
        );

        _cc.height = height;

        _cc.center = new Vector3(
            _cc.center.x,
            _bottomOffset + height * 0.5f,
            _cc.center.z
        );

        float crouchT = Mathf.InverseLerp(
            _standHeight,
            _crouchHeight,
            height
        );

        Vector3 cameraPosition = _cameraPointBaseLocalPosition;

        cameraPosition.y =
            _standCameraY - _cameraCrouchDrop * crouchT;

        _cameraPoint.localPosition = cameraPosition;
    }

    private bool CanStandUp()
    {
        float extraHeight = _standHeight - _cc.height;

        if (extraHeight <= 0.01f)
            return true;

        float radius = _cc.radius * 0.9f;

        Vector3 origin = transform.position +
            Vector3.up * (_bottomOffset + _cc.height - radius);

        return !Physics.SphereCast(
            origin,
            radius,
            Vector3.up,
            out _,
            extraHeight + 0.05f,
            _ceilingMask,
            QueryTriggerInteraction.Ignore
        );
    }

    private void UpdateJumpTimers(bool grounded)
    {
        _coyoteTimer = grounded
            ? _settings.coyoteTime
            : _coyoteTimer - Time.deltaTime;

        if (_jumpAction != null &&
            _jumpAction.WasPressedThisFrame())
        {
            _jumpBufferTimer = _settings.jumpBufferTime;
        }
        else
        {
            _jumpBufferTimer -= Time.deltaTime;
        }
    }

    private void HandleJump(bool canJump, bool wantsJump)
    {
        if (!canJump || !wantsJump)
            return;

        _verticalVelocity = _settings.jumpForce;
        _coyoteTimer = 0f;
        _jumpBufferTimer = 0f;
        _slamming = false;
    }

    private void HandleSlam(bool grounded)
    {
        if (grounded)
        {
            _slamming = false;
            return;
        }

        if (!_slamming &&
            _slamAction != null &&
            _slamAction.WasPressedThisFrame())
        {
            _verticalVelocity = -_settings.slamForce;
            _slamming = true;
        }
    }

    private void HandleHorizontalMovement(
        bool grounded,
        bool wantsJump,
        Vector3 inputDir,
        float speed)
    {
        if (grounded)
        {
            if (!wantsJump)
            {
                _horizontalVelocity = Vector3.Lerp(
                    _horizontalVelocity,
                    inputDir * speed,
                    Time.deltaTime * 14f
                );
            }
        }
        else
        {
            if (inputDir != Vector3.zero)
            {
                _horizontalVelocity +=
                    inputDir * (speed * 3.6f * Time.deltaTime);
            }

            _horizontalVelocity = Vector3.ClampMagnitude(
                _horizontalVelocity,
                _settings.airSpeedMax
            );
        }
    }

    private void HandleGravity(bool grounded)
    {
        if (grounded && _verticalVelocity < 0f)
        {
            _verticalVelocity = -1f;
            return;
        }

        if (grounded)
            return;

        float gravityMultiplier = _slamming
            ? _settings.gravityScale
            : _settings.gravityScale *
              (_verticalVelocity < 0f
                  ? _settings.fallGravityMult
                  : 1f);

        _verticalVelocity +=
            Physics.gravity.y * gravityMultiplier * Time.deltaTime;
    }

    private bool FlyPressedThisFrame()
    {
        if (_flyAction != null)
            return _flyAction.WasPressedThisFrame();

        return Keyboard.current != null &&
               Keyboard.current.fKey.wasPressedThisFrame;
    }

    private bool HandleFlight(bool grounded, bool frozen)
    {
        if (!_canFly)
            return false;

        if (_slamming)
            _flightState = FlightState.None;

        if (_flightState == FlightState.None)
        {
            if (!frozen && grounded && FlyPressedThisFrame())
            {
                _flightState = FlightState.Rising;
                _verticalVelocity = _flightLiftSpeed;
                _slamming = false;
                _coyoteTimer = 0f;
                _jumpBufferTimer = 0f;
            }
            else
            {
                return false;
            }
        }

        switch (_flightState)
        {
            case FlightState.Rising:
                _verticalVelocity = Mathf.MoveTowards(
                    _verticalVelocity,
                    0f,
                    _flightRiseDecel * Time.deltaTime
                );

                if (_verticalVelocity <= 0.05f)
                {
                    _verticalVelocity = 0f;
                    _hoverTimer = _flightHoverTime;
                    _flightState = FlightState.Hovering;
                }
                break;

            case FlightState.Hovering:
                _verticalVelocity = 0f;
                _hoverTimer -= Time.deltaTime;

                if (_hoverTimer <= 0f)
                    _flightState = FlightState.Descending;
                break;

            case FlightState.Descending:
                _verticalVelocity = Mathf.Lerp(
                    _verticalVelocity,
                    -_flightDescendSpeed,
                    _flightDescendSmooth * Time.deltaTime
                );

                if (grounded)
                {
                    _verticalVelocity = -1f;
                    _flightState = FlightState.None;
                    return false;
                }
                break;
        }

        return true;
    }
}
