using System;
using UnityEngine;

namespace Quantum
{
    public class AnimationView : QuantumEntityViewComponent<CustomViewContext>
    {
        [SerializeField] private Animator animator;
        
        private int _velocityParameter;
        private int _isGroundedParameter;
        private int _jumpParameter;

        public override void OnInitialize()
        {
            _velocityParameter = Animator.StringToHash("Velocity");
            _isGroundedParameter = Animator.StringToHash("IsGrounded");
            _jumpParameter = Animator.StringToHash("Jump");

            QuantumEvent.Subscribe(listener: this, handler: (EventOnJump e) => OnJump(e));
        }

        private void OnJump(EventOnJump e)
        {
            animator.SetTrigger(_jumpParameter);
        }

        public override void OnUpdateView()
        {
            var kcc = PredictedFrame.Get<CharacterController3D>(EntityRef);
            
            animator.SetFloat(_velocityParameter, kcc.Velocity.Magnitude.AsFloat);
            animator.SetBool(_isGroundedParameter, kcc.Grounded);
        }
    }
}