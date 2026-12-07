using UnityEngine;

namespace PokeMaster.UI
{
    /// <summary>
    /// Keeps an attached VFX root glued to an animated skeletal bone's exact world position + socket offset,
    /// while preserving upright orientation in modelRoot space so UE3 Z-up StartLocation/StartVelocity/Rotation
    /// never get tilted 90 deg sideways by rotated skeleton bones (b_Pelvis, b_Spine1, b_WeiBa04, etc.).
    /// </summary>
    public sealed class PokedexVfxBoneFollower : MonoBehaviour
    {
        public Transform targetBone;
        public Transform modelRoot;
        public Transform holderRoot;
        public Vector3 boneLocalOffset;
        public Quaternion localEmitterRotation = Quaternion.identity;
        public bool anchorToPedestalFloor;

        public void SyncNow()
        {
            if (modelRoot == null)
                return;

            if (anchorToPedestalFloor && holderRoot != null)
            {
                // Socket offsets are authored in raw skeleton units; convert them through the (scaled) bone/model
                // transform so floor effects land under the real feet instead of at an unscaled stage distance.
                Transform refTf = targetBone != null ? targetBone : modelRoot;
                Vector3 socketWorld = refTf.TransformPoint(boneLocalOffset);
                Vector3 socketHolder = holderRoot.InverseTransformPoint(socketWorld);
                float scaledY = Mathf.Max(0f, boneLocalOffset.y) * Mathf.Max(0.05f, modelRoot.localScale.x);
                Vector3 floorLocal = new Vector3(
                    socketHolder.x,
                    0.02f + scaledY,
                    socketHolder.z);
                Vector3 worldPos = holderRoot.TransformPoint(floorLocal);
                transform.localPosition = modelRoot.InverseTransformPoint(worldPos);
                transform.localRotation = localEmitterRotation;
                return;
            }

            if (targetBone == null)
                return;
            Vector3 boneWorldPos = targetBone.TransformPoint(boneLocalOffset);
            transform.localPosition = modelRoot.InverseTransformPoint(boneWorldPos);
            transform.localRotation = localEmitterRotation;
        }

        private void LateUpdate()
        {
            SyncNow();
        }
    }
}
