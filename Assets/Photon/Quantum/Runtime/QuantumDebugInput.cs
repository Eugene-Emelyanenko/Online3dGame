namespace Quantum {
  using System;
  using Photon.Deterministic;
  using UnityEngine;
  using UnityEngine.InputSystem;

  [DisallowMultipleComponent]
  public class QuantumDebugInput : MonoBehaviour {
    [SerializeField] private string moveActionName = "Move";
    [SerializeField] private string sprintActionName = "Sprint";
    [SerializeField] private string jumpActionName = "Jump";

    private InputAction _move;
    private InputAction _sprint;
    private InputAction _jump;

    private void Awake() {
      _move = InputSystem.actions.FindAction(moveActionName);
      _sprint = InputSystem.actions.FindAction(sprintActionName);
      _jump = InputSystem.actions.FindAction(jumpActionName);
    }

    private void OnEnable() {
      _move.Enable();
      _sprint.Enable();
      _jump.Enable();

      QuantumCallback.Subscribe(this, (CallbackPollInput cb) => Poll(cb));
    }

    private void OnDisable() {
      QuantumCallback.UnsubscribeListener(this);
      _move.Disable();
      _sprint.Disable();
      _jump.Disable();
    }

    private void Poll(CallbackPollInput cb) {
      Quantum.Input i = new Quantum.Input();

      i.Direction = new FPVector2(_move.ReadValue<Vector2>().x.ToFP(), _move.ReadValue<Vector2>().y.ToFP());
      i.Jump = _jump.IsPressed();
      i.Sprint = _sprint.IsPressed();
      
      cb.SetInput(i, DeterministicInputFlags.Repeatable);
    }
  }
}