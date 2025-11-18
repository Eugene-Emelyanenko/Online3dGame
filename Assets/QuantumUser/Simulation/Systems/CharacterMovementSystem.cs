namespace Quantum
{
    using Photon.Deterministic;
    public unsafe class CharacterMovementSystem : SystemMainThreadFilter<CharacterMovementSystem.Filter>, ISignalOnPlayerAdded
    {
        public struct Filter
        {
            public EntityRef Entity;
            public Transform3D* Transform;
            public CustomCharacterController3D* KCC;
        }

        public void OnPlayerAdded(Frame f, PlayerRef player, bool firstTime)
        {
            
        }


        public override void Update(Frame f, ref Filter filter)
        {
            var config = f.FindAsset(filter.KCC->QuerySettings);
            filter.KCC->LastQueryResult = config.ComputeRawMovement(f, filter.Entity, filter.Transform, default);
        }
    }
}