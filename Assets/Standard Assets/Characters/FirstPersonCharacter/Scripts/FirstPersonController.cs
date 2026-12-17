using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
/* Note: animations are called via the controller for both the character and capsule using animator null checks
 */


[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(PlayerInput))]
public class FirstPersonController : MonoBehaviour{

    public enum ControlScheme
    {
        /// <summary>WASD to walk/strafe, mouse to look (yaw and pitch).</summary>
        MouseKeyboard,
        /// <summary>No mouse: Up/W and Down/S walk, Left/A and Right/D turn.</summary>
        Keyboard,
    }

    [Header("Settings")]
    [Tooltip("Set per session by SilctonSettings (researcher-configured).")]
    public ControlScheme controlScheme = ControlScheme.MouseKeyboard;
    public float moveSpeed = 5f;
    public float gravity = -9.81f;
    [Tooltip("MouseKeyboard scheme: degrees of rotation per unit of pointer movement.")]
    public float mouseSensitivity = 0.1f;
    [Tooltip("Keyboard scheme: turning speed in degrees per second.")]
    public float keyboardTurnSpeed = 90f;
    public float verticalLookLimit = 80f;
    public Transform cameraTransform;

    private CharacterController controller;
    private PlayerInput playerInput;
    private InputAction moveAction;
    private InputAction lookAction;

    private Vector2 moveInput;
    private Vector2 lookInput;
    private float verticalVelocity;
    private float cameraPitch = 0f;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        playerInput = GetComponent<PlayerInput>();

        moveAction = playerInput.actions["Move"];
        lookAction = playerInput.actions["Look"];
    }

    private void Update()
    {
        if (controlScheme == ControlScheme.Keyboard)
        {
            ReadKeyboardScheme(out float forward, out float turn);
            moveInput = new Vector2(0f, forward); // no strafing in the keyboard scheme
            HandleKeyboardTurn(turn);
        }
        else
        {
            moveInput = moveAction.ReadValue<Vector2>();
            lookInput = lookAction.ReadValue<Vector2>();
            HandleLook();
        }

        HandleMovement();
    }

    private void ReadKeyboardScheme(out float forward, out float turn)
    {
        forward = 0f;
        turn = 0f;
        Keyboard kb = Keyboard.current;
        if (kb == null) return;

        if (kb.upArrowKey.isPressed || kb.wKey.isPressed) forward += 1f;
        if (kb.downArrowKey.isPressed || kb.sKey.isPressed) forward -= 1f;
        if (kb.rightArrowKey.isPressed || kb.dKey.isPressed) turn += 1f;
        if (kb.leftArrowKey.isPressed || kb.aKey.isPressed) turn -= 1f;
    }

    private void HandleKeyboardTurn(float turn)
    {
        // Keep the view level: there is no way to look up or down without a mouse.
        cameraPitch = 0f;
        cameraTransform.localRotation = Quaternion.identity;
        transform.Rotate(Vector3.up * turn * keyboardTurnSpeed * Time.deltaTime);
    }

    private void HandleLook()
    {
        float mouseX = lookInput.x * mouseSensitivity;
        float mouseY = lookInput.y * mouseSensitivity;

        cameraPitch -= mouseY;
        cameraPitch = Mathf.Clamp(cameraPitch, -verticalLookLimit, verticalLookLimit);

        cameraTransform.localRotation = Quaternion.Euler(cameraPitch, 0f, 0f);
        transform.Rotate(Vector3.up * mouseX);
    }

    private void HandleMovement()
    {
        Vector3 move = transform.right * moveInput.x + transform.forward * moveInput.y;
        move *= moveSpeed;

        if (controller.isGrounded && verticalVelocity < 0)
            verticalVelocity = -2f;

        verticalVelocity += gravity * Time.deltaTime;
        move.y = verticalVelocity;

        controller.Move(move * Time.deltaTime);
    }
}
