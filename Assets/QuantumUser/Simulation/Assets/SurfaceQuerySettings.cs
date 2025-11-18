using System;
using System.Runtime.CompilerServices;
using Photon.Deterministic;
using Quantum.Core;

namespace Quantum
{
    public unsafe partial class SurfaceQuerySettings : AssetObject
    {
        public FPVector3 Offset = new FPVector3(FP._0, FP._0_50, FP._0);
        public FP Radius = FP._0_50;
        public FP Height = FP._2;
        public FP MaxPenetration = FP._0_05;
        public FP PenetrationCorrection = FP._0_50;
        public FP Extent = FP._0_10;
        public Int32 MaxContacts = 8;
        public LayerMask LayerMask = -1;
        public Boolean UseManifoldNormal = false;
        public FP MaxSlope = 60;
        public FPVector3 Gravity = new FPVector3(FP._0, -FP._10, FP._0);
        
        public FP GravityStrength { get; private set; }
        public FPVector3 GravityNormalized { get; private set; }
        /*
        public Boolean AirControl = true;
        public FP Acceleration = 25;
        public FP Braking = FP._0_10;
        public FP BaseJumpImpulse = 4;
        public FP MaxSpeed = 3;
        public FP MaxSlopeSpeed = FP._5;
        */

        public override void Loaded(IResourceManager resourceManager, Native.Allocator allocator)
        {
            GravityStrength = Gravity.Magnitude;
            GravityNormalized = Gravity.Normalized;
            PenetrationCorrection = FPMath.Clamp01(PenetrationCorrection);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SurfaceQueryResult ComputeRawMovement(
            FrameBase frame,
            EntityRef entity,
            Transform3D* transform,
            FPVector3 direction,
            IKCCCallbacks3D callback = null,
            int? layerMask = null,
            bool? useManifoldNormal = null)
        {
            return ComputeRawMovement((FrameThreadSafe)frame, entity, transform, direction, callback, layerMask, useManifoldNormal);
        }
        
        public SurfaceQueryResult ComputeRawMovement(
            FrameThreadSafe frame,
            EntityRef entity,
            Transform3D* transform,
            FPVector3 direction,
            IKCCCallbacks3D callback = null,
            int? layerMask = null,
            bool? useManifoldNormal = null)
        {
            var movementPack = new SurfaceQueryResult()
            {
                Type = SurfaceMovementType.FreeFall,
                Tangent = direction.Normalized
            };

            var offsetPosition = transform->Position;
            offsetPosition.X.RawValue += Offset.X.RawValue;
            offsetPosition.Y.RawValue += Offset.Y.RawValue;
            offsetPosition.Z.RawValue += Offset.Z.RawValue;

            var useManifold = useManifoldNormal ?? UseManifoldNormal;

            FPVector3 negGravity;
            negGravity.X.RawValue = -GravityNormalized.X.RawValue;
            negGravity.Y.RawValue = -GravityNormalized.Y.RawValue;
            negGravity.Z.RawValue = -GravityNormalized.Z.RawValue;

            FP queryRadius;
            queryRadius.RawValue = Radius.RawValue + Extent.RawValue;
            FP capsuleExtent = (Height / 2) - Radius;

            Draw.Capsule(offsetPosition, queryRadius, capsuleExtent, color: new ColorRGBA(255, 0, 0, 125));
            
            var hits = frame.Physics3D.OverlapShape(offsetPosition,
                FPQuaternion.Identity,
                Shape3D.CreateCapsule(queryRadius, capsuleExtent),
                layerMask ?? LayerMask,
                QueryOptions.HitAll | QueryOptions.ComputeDetailedInfo);

            if (hits.Count > 0)
            {
                var initialized = false;
                
                hits.Sort(offsetPosition);

                var count = Math.Min(MaxContacts, hits.Count);

                for (var i = 0; i < hits.Count; i++)
                {
                    var curHit = hits.HitsBuffer + i;

                    if (entity == curHit->Entity)
                    {
                        continue;
                    }

                    var contactPoint = curHit->Point;

                    FPVector3 contactToCenter;
                    contactToCenter.X.RawValue = offsetPosition.X.RawValue - contactPoint.X.RawValue;
                    contactToCenter.Y.RawValue = offsetPosition.Y.RawValue - contactPoint.Y.RawValue;
                    contactToCenter.Z.RawValue = offsetPosition.Z.RawValue - contactPoint.Z.RawValue;

                    FPVector3 localNormal;
                    FP penetration;

                    if (useManifold)
                    {
                        localNormal = curHit->Normal;
                        penetration.RawValue = curHit->OverlapPenetration.RawValue - Extent.RawValue;
                    }
                    
                    else if (curHit->IsDynamic == false &&
                             curHit->GetStaticCollider(frame).ShapeType == Shape3DType.Mesh)
                    {
                        localNormal = FPVector3.Normalize(contactToCenter, out penetration);
                        penetration.RawValue = Radius.RawValue - penetration.RawValue;
                    }

                    else
                    {
                        Assert.Check(curHit->IsDynamic ||
                                     curHit->GetStaticCollider(frame).ShapeType != Shape3DType.Terrain);

                        localNormal = FPVector3.Normalize(contactToCenter, out penetration);

                        var contactNormal = curHit->Normal;

                        FP dotNormal;
                        dotNormal.RawValue = ((contactToCenter.X.RawValue * contactNormal.X.RawValue + FP.MulRound) >> 
                                              FP.MulShift) +
                                             ((contactToCenter.Y.RawValue * contactNormal.Y.RawValue + FP.MulRound) >> 
                                              FP.MulShift) +
                                             ((contactToCenter.Z.RawValue * contactNormal.Z.RawValue + FP.MulRound) >>
                                              FP.MulShift);
                        if (dotNormal.RawValue < 0)
                        {
                            localNormal.X.RawValue = -localNormal.X.RawValue;
                            localNormal.Y.RawValue = -localNormal.Y.RawValue;
                            localNormal.Z.RawValue = -localNormal.Z.RawValue;
                        }
                        else
                        {
                            penetration.RawValue = -penetration.RawValue;
                        }

                        penetration.RawValue += Radius.RawValue;
                    }

                    if (curHit->IsTrigger)
                    {
                        if (callback != null && penetration.RawValue >= 0)
                        {
                            callback.OnCharacterTrigger3D(frame, entity, *curHit);
                        }

                        continue;
                    }

                    if (penetration.RawValue < 0)
                    {
                        if (movementPack.Grounded)
                        {
                            break;
                        }

                        var angle = FPVector3.Angle(negGravity, localNormal);

                        if (angle.RawValue <= MaxSlope.RawValue)
                        {
                            movementPack.Grounded = true;
                            movementPack.GroundNormal = localNormal;
                            break;
                        }

                        count--;
                        continue;
                    }

                    if (callback != null && !callback.OnCharacterCollision3D(frame, entity, *curHit))
                    {
                        continue;
                    }

                    count--;

                    if (!initialized)
                    {
                        movementPack.NearestNormal = localNormal;
                        movementPack.Penetration.RawValue = penetration.RawValue;
                    }

                    if (penetration.RawValue >= 0L)
                    {
                        var angle = FPVector3.Angle(negGravity, localNormal);

                        if (angle.RawValue <= MaxSlope.RawValue)
                        {
                            if (!initialized || !movementPack.Grounded)
                            {
                                FP d;
                                d.RawValue = ((direction.X.RawValue * localNormal.X.RawValue + FP.MulRound) >>
                                              FP.MulShift) +
                                             ((direction.Y.RawValue * localNormal.Y.RawValue + FP.MulRound) >>
                                              FP.MulShift) +
                                             ((direction.Z.RawValue * localNormal.Z.RawValue + FP.MulRound) >>
                                              FP.MulShift);
                                FPVector3 tangentDir;
                                tangentDir.X.RawValue = direction.X.RawValue -
                                                        ((localNormal.X.RawValue * d.RawValue + FP.MulRound) >>
                                                         FP.MulShift);
                                tangentDir.Y.RawValue = direction.Y.RawValue -
                                                        ((localNormal.Y.RawValue * d.RawValue + FP.MulRound) >>
                                                         FP.MulShift);
                                tangentDir.Z.RawValue = direction.Z.RawValue -
                                                        ((localNormal.Z.RawValue * d.RawValue + FP.MulRound) >>
                                                         FP.MulShift);

                                movementPack.Tangent = tangentDir.Normalized;
                                movementPack.GroundNormal = localNormal;
                            }

                            movementPack.Grounded = true;
                            movementPack.Type =
                                (direction.X.RawValue | direction.Y.RawValue | direction.Z.RawValue) == 0L
                                    ? SurfaceMovementType.None
                                    : SurfaceMovementType.Horizontal;
                        }
                        else
                        {
                            if (!initialized)
                            {
                                FP vectorDir;
                                vectorDir.RawValue =
                                    ((negGravity.X.RawValue * localNormal.X.RawValue + FP.MulRound) >> FP.MulShift) +
                                    ((negGravity.Y.RawValue * localNormal.Y.RawValue + FP.MulRound) >> FP.MulShift) +
                                    ((negGravity.Z.RawValue * localNormal.Z.RawValue + FP.MulRound) >> FP.MulShift);

                                if (vectorDir.RawValue > FP.Raw.EN2)
                                {
                                    FPVector3 projectedVertical;
                                    projectedVertical.X.RawValue =
                                        ((localNormal.X.RawValue * vectorDir.RawValue + FP.MulRound) >> FP.MulShift) -
                                        negGravity.X.RawValue;
                                    projectedVertical.Y.RawValue =
                                        ((localNormal.Y.RawValue * vectorDir.RawValue + FP.MulRound) >> FP.MulShift) -
                                        negGravity.Y.RawValue;
                                    projectedVertical.Z.RawValue =
                                        ((localNormal.Z.RawValue * vectorDir.RawValue + FP.MulRound) >> FP.MulShift) -
                                        negGravity.Z.RawValue;

                                    movementPack.SlopeTangent = projectedVertical.Normalized;
                                    movementPack.Type = SurfaceMovementType.SlopeFall;
                                }
                            }
                        }

                        movementPack.Contacts++;

                        FPVector3 localCorrection;
                        localCorrection.X.RawValue = (localNormal.X.RawValue * penetration.RawValue + FP.MulRound) >>
                                                     FP.MulShift;
                        localCorrection.Y.RawValue = (localNormal.Y.RawValue * penetration.RawValue + FP.MulRound) >>
                                                     FP.MulShift;
                        localCorrection.Z.RawValue = (localNormal.Z.RawValue * penetration.RawValue + FP.MulRound) >>
                                                     FP.MulShift;

                        if (!initialized)
                        {
                            movementPack.Correction = localCorrection;
                        }
                        else
                        {
                            var accumCorrectionDir =
                                FPVector3.Normalize(movementPack.Correction, out var accCorrectionMag);
                            
                            FPVector3 correctionDir;

                            FPVector3 crossAccumLocal;
                            crossAccumLocal.X.RawValue =
                                ((accumCorrectionDir.Y.RawValue * localNormal.Z.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((accumCorrectionDir.Z.RawValue * localNormal.Y.RawValue + FP.MulRound) >> FP.MulShift);
                            crossAccumLocal.Y.RawValue =
                                ((accumCorrectionDir.Z.RawValue * localNormal.X.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((accumCorrectionDir.X.RawValue * localNormal.Z.RawValue + FP.MulRound) >> FP.MulShift);
                            crossAccumLocal.Z.RawValue =
                                ((accumCorrectionDir.X.RawValue * localNormal.Y.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((accumCorrectionDir.Y.RawValue * localNormal.X.RawValue + FP.MulRound) >> FP.MulShift);

                            correctionDir.X.RawValue =
                                ((crossAccumLocal.Y.RawValue * accumCorrectionDir.Z.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((crossAccumLocal.Z.RawValue * accumCorrectionDir.Y.RawValue + FP.MulRound) >>
                                 FP.MulShift);
                            correctionDir.Y.RawValue =
                                ((crossAccumLocal.Z.RawValue * accumCorrectionDir.X.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((crossAccumLocal.X.RawValue * accumCorrectionDir.Z.RawValue + FP.MulRound) >>
                                 FP.MulShift);
                            correctionDir.Z.RawValue =
                                ((crossAccumLocal.X.RawValue * accumCorrectionDir.Y.RawValue + FP.MulRound) >>
                                 FP.MulShift) -
                                ((crossAccumLocal.Y.RawValue * accumCorrectionDir.X.RawValue + FP.MulRound) >>
                                 FP.MulShift);

                            correctionDir = FPVector3.Normalize(correctionDir);

                            FP correctionDirDotNormal;
                            correctionDirDotNormal.RawValue =
                                ((correctionDir.X.RawValue * localNormal.X.RawValue + FP.MulRound) >> FP.MulShift) +
                                ((correctionDir.Y.RawValue * localNormal.Y.RawValue + FP.MulRound) >> FP.MulShift) +
                                ((correctionDir.Z.RawValue * localNormal.Z.RawValue + FP.MulRound) >> FP.MulShift);

                            FP correctionMag;

                            if (correctionDirDotNormal.RawValue > FP.Raw._0_50 ||
                                correctionDirDotNormal.RawValue < -FP.Raw._0_50)
                            {
                                FP correctionDorNormal;
                                correctionDorNormal.RawValue =
                                    ((movementPack.Correction.X.RawValue * localNormal.X.RawValue + FP.MulRound) >>
                                     FP.MulShift) +
                                    ((movementPack.Correction.Y.RawValue * localNormal.Y.RawValue + FP.MulRound) >>
                                     FP.MulShift) +
                                    ((movementPack.Correction.Z.RawValue * localNormal.Z.RawValue + FP.MulRound) >>
                                     FP.MulShift);

                                correctionMag.RawValue =
                                    ((penetration.RawValue - correctionDorNormal.RawValue) << FPLut.PRECISION) /
                                    correctionDorNormal.RawValue;
                            }
                            else
                            {
                                correctionMag.RawValue = penetration.RawValue - accCorrectionMag.RawValue;
                                correctionDir = accumCorrectionDir;
                            }

                            if (correctionMag.RawValue > 0)
                            {
                                movementPack.Correction.X.RawValue +=
                                    (correctionDir.X.RawValue * correctionMag.RawValue + FP.MulRound) >> FP.MulShift;
                                movementPack.Correction.Y.RawValue +=
                                    (correctionDir.Y.RawValue * correctionMag.RawValue + FP.MulRound) >> FP.MulShift;
                                movementPack.Correction.Z.RawValue +=
                                    (correctionDir.Z.RawValue * correctionMag.RawValue + FP.MulRound) >> FP.MulShift;
                            }
                        }

                        movementPack.AvgNormal.X.RawValue += localNormal.X.RawValue;
                        movementPack.AvgNormal.Y.RawValue += localNormal.Y.RawValue;
                        movementPack.AvgNormal.Z.RawValue += localNormal.Z.RawValue;
                    }

                    initialized = true;
                }

                if (movementPack.Contacts > 1)
                {
                    movementPack.AvgNormal.X.RawValue /= movementPack.Contacts;
                    movementPack.AvgNormal.Y.RawValue /= movementPack.Contacts;
                    movementPack.AvgNormal.Z.RawValue /= movementPack.Contacts;
                }
            }

            return movementPack;
        }
    }
}