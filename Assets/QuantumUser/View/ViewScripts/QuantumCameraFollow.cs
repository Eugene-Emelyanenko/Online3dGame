using UnityEngine;

namespace Quantum
{
    public class QuantumCameraFollow : QuantumEntityViewComponent<CustomViewContext>
    {
        [SerializeField] private Vector3 followOffset;
        [SerializeField] private Vector3 lookOffset;
        [SerializeField] private float lerpSpeed = 4f;
        private bool _local;
        private Vector3 _currentLookPos;

        public override void OnActivate(Frame frame)
        {
            var link = frame.Get<PlayerLink>(EntityRef);
            _local = Game.PlayerIsLocal(link.Player);
        }

        public override void OnUpdateView()
        {
            if(!_local) return;

            var desiredPos = transform.position + followOffset;
            var currentPos = ViewContext.MyCamera.transform.position;
            ViewContext.MyCamera.transform.position = Vector3.Lerp(currentPos, desiredPos, Time.deltaTime * lerpSpeed);
            
            var lookPos = transform.TransformPoint(lookOffset);
            _currentLookPos = Vector3.Lerp(_currentLookPos, lookPos, Time.deltaTime * lerpSpeed);
            ViewContext.MyCamera.transform.LookAt(_currentLookPos);
        }
    }
}