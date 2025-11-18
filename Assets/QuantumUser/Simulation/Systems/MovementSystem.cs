namespace Quantum
{
    using Photon.Deterministic;

    public unsafe class MovementSystem : SystemMainThreadFilter<MovementSystem.Filter>, ISignalOnPlayerAdded
    {
        public struct Filter
        {
            public EntityRef Entity;
            public Transform3D* Transform;
            public CharacterController3D* KCC;
            public PlayerLink* Link;
            public MoveConfig* MoveConfig;
        }

        private readonly FP _turnSpeedDeg = 540;

        public void OnPlayerAdded(Frame f, PlayerRef player, bool firstTime)
        {
            var runtimePlayer = f.GetPlayerData(player);

            var entity = f.Create(runtimePlayer.PlayerAvatar);

            if (f.Unsafe.TryGetPointer<PlayerLink>(entity, out var playerLink))
            {
                playerLink->Player = player;
            }

            if (f.Unsafe.TryGetPointer<Transform3D>(entity, out var transform))
            {
                transform->Position = GetSpawnPosition(player);
            }
        }

        private FPVector3 GetSpawnPosition(int playerNumber)
        {
            return new FPVector3(-4 + (playerNumber * 2) + 1, 0, 0);
        }

        public override void Update(Frame f, ref Filter filter)
        {
            var input = f.GetPlayerInput(filter.Link->Player);
            
            FPVector2 dir = input->Direction;
            if (dir.Magnitude > FP._1) dir = dir.Normalized;
            
            filter.KCC->MaxSpeed = input->Sprint.IsDown
                ? filter.MoveConfig->SprintSpeed
                : filter.MoveConfig->WalkSpeed;
            
            filter.KCC->Move(f, filter.Entity, dir.XOY);

            //Jump
            if (input->Jump.WasPressed)
            {
                filter.KCC->Jump(f);
                f.Events.OnJump(filter.Entity);
            }

            //Rotation
            FP maxStep = _turnSpeedDeg * FP.Deg2Rad * f.DeltaTime;

            var currentRot = filter.Transform->Rotation;
            FPVector3 currentFwd = currentRot * FPVector3.Forward;

            FPVector3 vel = filter.KCC->Velocity;
            vel.Y = 0;

            if (vel.Magnitude > FP.EN2)
            {
                FPVector3 targetFwd = vel.Normalized;

                FP dot = FPVector3.Dot(currentFwd, targetFwd);
                dot = FPMath.Clamp(dot, -FP._1, FP._1);
                FP angle = FPMath.Acos(dot);

                if (angle > FP.EN4)
                {
                    FP step = FPMath.Min(maxStep, angle);

                    FPVector3 axis = FPVector3.Cross(currentFwd, targetFwd);
                    axis = (axis.SqrMagnitude <= FP.EN5) ? FPVector3.Up : axis.Normalized;

                    var delta = FPQuaternion.AngleAxis(step * FP.Rad2Deg, axis);
                    currentRot = delta * currentRot;
                    currentRot = FPQuaternion.LookRotation(currentRot * FPVector3.Forward, FPVector3.Up);
                    filter.Transform->Rotation = currentRot;
                }
            }
        }
    }
}