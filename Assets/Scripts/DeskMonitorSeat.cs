using System.Collections;
using System.Collections.Generic;
using EasyPeasyFirstPersonController;
using UnityEngine;
using UnityEngine.InputSystem;

public class DeskMonitorSeat : MonoBehaviour
{
    public static bool firstBoot = true;

    private const float InteractRange = 2.5f;
    private const float TransitionTime = 0.3f;

    private bool _seated;
    private bool _busy;
    private bool _initialEnter = true;

    private Transform _originalParent;
    private Vector3 _originalLocalPosition;
    private Quaternion _originalLocalRotation;

    private FirstPersonController _fpc;
    private ScreenPopController _effect;
    private readonly List<Behaviour> _disabled = new List<Behaviour>();

    [SerializeField] private Transform player;
    [SerializeField] private Transform playerCamera;
    [SerializeField] private Transform viewPoint;
    [SerializeField] private minigameInputController monitorInput;
    [SerializeField] private GameObject controller;

    [SerializeField] private GameObject prompt;
    [SerializeField] private GameObject crosshair;
    [SerializeField] private GameObject tutorial;
    [SerializeField] private GameObject heldText;

    [SerializeField] private AudioClip sitSound;
    [SerializeField] private Behaviour[] disableWhileSeated;

    //Setup
    private IEnumerator Start()
    {
        firstBoot = true;
        _effect = controller.GetComponent<ScreenPopController>();
        _fpc = player.GetComponentInChildren<FirstPersonController>(true);
        prompt.SetActive(false);
        FindFirstObjectByType<sceneController>().StartMinigame("mainMenu");

        yield return null;   //let other Starts finish
        yield return Enter();
    }

    //Input
    private void Update()
    {
        if (_busy) return;

        if (AssignmentManager.Dead)
        {
            prompt.SetActive(false);
            return;
        }

        if (_seated)
        {
            //ClassroomInput doesn't exist until the classroom has been active
            bool minigameOpen = ClassroomInput.Instance != null && ClassroomInput.Instance.MinigameOpen;
            if (!firstBoot && !minigameOpen && Keyboard.current.escapeKey.wasPressedThisFrame)
                StartCoroutine(Exit());
            return;
        }

        Vector3 offset = player.position - viewPoint.position;
        offset.y = 0f;
        bool near = offset.magnitude < InteractRange;
        prompt.SetActive(near);

        if (near && Keyboard.current.eKey.wasPressedThisFrame) StartCoroutine(Enter());
    }

    //Sitting down
    private IEnumerator Enter()
    {
        _busy = true;
        SFXManager.instance.PlaySFX(sitSound, transform, 0.3f);
        prompt.SetActive(false);

        DisablePlayer();
        crosshair.SetActive(false);
        tutorial.SetActive(false);
        heldText.SetActive(false);
        _effect.Trigger();

        //Ignore startup mouse tilt
        if (_initialEnter)
        {
            _fpc.ResetLook();
            _initialEnter = false;
        }

        _originalParent = playerCamera.parent;
        _originalLocalPosition = playerCamera.localPosition;
        _originalLocalRotation = playerCamera.localRotation;
        playerCamera.SetParent(null, true);

        yield return MoveCamera(viewPoint.position, viewPoint.rotation);

        //Virtual cursor needs an unlocked mouse
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;

        monitorInput.StartInput();
        _seated = true;
        _busy = false;
    }

    //Standing up
    private IEnumerator Exit()
    {
        _busy = true;
        monitorInput.LeaveOn();
        crosshair.SetActive(true);
        tutorial.SetActive(true);
        heldText.SetActive(true);

        SFXManager.instance.PlaySFX(sitSound, transform, 0.3f);
        _effect.Trigger();

        Vector3 homePosition = _originalParent.TransformPoint(_originalLocalPosition);
        Quaternion homeRotation = _originalParent.rotation * _originalLocalRotation;
        yield return MoveCamera(homePosition, homeRotation);

        playerCamera.SetParent(_originalParent, true);
        playerCamera.localPosition = _originalLocalPosition;
        playerCamera.localRotation = _originalLocalRotation;

        foreach (Behaviour behaviour in _disabled)
        {
            if (behaviour != null) behaviour.enabled = true;
        }
        _disabled.Clear();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        _seated = false;
        _busy = false;
    }

    //Player components
    private void DisablePlayer()
    {
        _disabled.Clear();

        foreach (Behaviour behaviour in player.GetComponentsInChildren<Behaviour>())
        {
            if (behaviour == this || !behaviour.enabled) continue;
            if (behaviour is Camera or AudioListener or AudioSource) continue;

            string space = behaviour.GetType().Namespace;
            if (space != null && space.StartsWith("UnityEngine.Rendering")) continue;   //keep post-processing

            _disabled.Add(behaviour);
            behaviour.enabled = false;
        }

        foreach (Behaviour behaviour in disableWhileSeated)
        {
            if (!behaviour.enabled) continue;

            _disabled.Add(behaviour);
            behaviour.enabled = false;
        }
    }

    //Camera movement
    private IEnumerator MoveCamera(Vector3 toPosition, Quaternion toRotation)
    {
        Vector3 fromPosition = playerCamera.position;
        Quaternion fromRotation = playerCamera.rotation;

        for (float t = 0f; t < 1f; t += Time.deltaTime / TransitionTime)
        {
            float eased = Mathf.SmoothStep(0f, 1f, t);
            playerCamera.SetPositionAndRotation(
                Vector3.Lerp(fromPosition, toPosition, eased),
                Quaternion.Slerp(fromRotation, toRotation, eased));
            yield return null;
        }
        playerCamera.SetPositionAndRotation(toPosition, toRotation);
    }
}