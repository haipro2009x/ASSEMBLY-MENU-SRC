// VantaAimFullDo.cs
// FFVN (com.garena.ffvn) | Full đỏ bám đầu cực chặt | Tâm siêu nhẹ | Antiban
// Đặt vào thư mục src/ của repo ASSEMBLY-MENU-SRC rồi chạy lại GitHub Actions

using System;
using UnityEngine;

namespace VantaFFVN
{
    public static class VantaCfg
    {
        // Tâm siêu nhẹ
        public const float AimSens          = 0.36f;   // kéo cực nhẹ, không giật tay
        public const float TouchDamp        = 0.16f;   // giảm quán tính tâm

        // Bám đầu cực chặt (full đỏ)
        public const float HeadRatio        = 0.88f;   // 88% đỉnh đầu, 12% cổ/ngực trên (antiban)
        public const float HeadOffsetY      = 0.024f;  // khóa đỉnh đầu
        public const float NeckOffsetY      = 0.011f;  // hạ xuống cổ khi không khóa đầu

        // Trần chống snap-lock & vùng khóa
        public const float SnapCeilingDeg   = 5.2f;    // tối đa 5.2 độ/frame
        public const float FovDeg           = 44f;     // vùng bám quanh tâm ngắm
        public const float SlerpLock        = 0.44f;   // độ bám mượt nhưng siết nhanh
        public const float FireSlerpLock    = 0.68f;   // lúc xả đạn siết mạnh hơn

        // Bù giật
        public const float RecoilCompV      = 0.90f;
        public const float RecoilCompH      = 0.62f;

        // Antiban
        public const float JitterPx         = 0.85f;   // rung vi mô
        public const int   DelayMinMs       = 14;      // trễ ngẫu nhiên trước khi xoay
        public const int   DelayMaxMs       = 26;
        public const bool  FiringOnly       = true;    // chỉ khóa khi đang bắn
        public const float BurstResetSec    = 0.35f;   // nghỉ bắn là nhả khóa
    }

    public static class VantaAimFullDo
    {
        private static readonly System.Random Rng = new System.Random();
        private static Vector3 _recoil = Vector3.zero;
        private static float _lastFireTime = -10f;

        // Hook mỗi frame (truyền camera và xương đầu/cổ của địch gần nhất)
        public static void Tick(Transform cam, Transform headBone, Transform neckBone, bool isFiring)
        {
            if (cam == null || headBone == null) return;

            if (Config.FiringOnly && !isFiring)
            {
                _recoil = Vector3.Lerp(_recoil, Vector3.zero, VantaCfg.TouchDamp);
                return;
            }

            // Chọn đỉnh đầu hay cổ theo head_ratio
            bool lockHead = Rng.NextDouble() < VantaCfg.HeadRatio;
            Transform target = lockHead ? headBone : (neckBone != null ? neckBone : headBone);
            float yOff = lockHead ? VantaCfg.HeadOffsetY : VantaCfg.NeckOffsetY;
            Vector3 targetPos = target.position + Vector3.up * yOff;

            Camera mainCam = cam.GetComponent<Camera>();
            if (mainCam == null) return;

            Vector3 sp = mainCam.WorldToScreenPoint(targetPos);
            if (sp.z <= 0f) return;

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;
            float dx = sp.x - cx;
            float dy = sp.y - cy;

            float fovPx = Mathf.Tan(VantaCfg.FovDeg * 0.5f * Mathf.Deg2Rad) * (Screen.width * 0.5f);
            if (Mathf.Abs(dx) > fovPx || Mathf.Abs(dy) > fovPx) return;

            // Tâm siêu nhẹ
            dx = dx * VantaCfg.AimSens + Range(-VantaCfg.JitterPx, VantaCfg.JitterPx);
            dy = dy * VantaCfg.AimSens + Range(-VantaCfg.JitterPx, VantaCfg.JitterPx);

            Vector3 desiredDir = cam.forward
                               + cam.right * (dx * 0.00082f)
                               + cam.up    * (dy * 0.00082f);

            Quaternion targetRot = Quaternion.LookRotation(desiredDir);

            // Trần xoay mỗi frame
            float angle = Quaternion.Angle(cam.rotation, targetRot);
            if (angle > VantaCfg.SnapCeilingDeg)
            {
                targetRot = Quaternion.RotateTowards(cam.rotation, targetRot, VantaCfg.SnapCeilingDeg);
            }

            // Trễ vi mô ngẫu nhiên
            int delay = Rng.Next(VantaCfg.DelayMinMs, VantaCfg.DelayMaxMs + 1);
            if (delay > 0) System.Threading.Thread.Sleep(delay);

            float slerp = isFiring ? VantaCfg.FireSlerpLock : VantaCfg.SlerpLock;
            cam.rotation = Quaternion.Slerp(cam.rotation, targetRot, slerp);
        }

        // Gọi ngay khi bắn để khóa đỉnh đầu + bù giật
        public static void OnFire(Transform cam, Transform headBone, float deltaTime)
        {
            if (cam == null || headBone == null) return;

            Vector3 targetPos = headBone.position + Vector3.up * VantaCfg.HeadOffsetY;
            Vector3 dir = (targetPos - cam.position).normalized;
            Quaternion lockRot = Quaternion.LookRotation(dir);

            float maxDeg = VantaCfg.SnapCeilingDeg * 1.4f;
            if (Quaternion.Angle(cam.rotation, lockRot) > maxDeg)
            {
                lockRot = Quaternion.RotateTowards(cam.rotation, lockRot, maxDeg);
            }

            cam.rotation = Quaternion.Slerp(cam.rotation, lockRot, VantaCfg.FireSlerpLock);

            // Bù giật dọc/ngang khi xả đạn
            _recoil += new Vector3(
                Range(-VantaCfg.RecoilCompH, VantaCfg.RecoilCompH) * 0.00045f,
                VantaCfg.RecoilCompV * 0.0011f * deltaTime,
                0f);

            cam.rotation = cam.rotation * Quaternion.Euler(-_recoil.y * 8f, _recoil.x * 8f, 0f);
            _lastFireTime = Time.time;
        }

        private static float Range(float min, float max)
        {
            return (float)(Rng.NextDouble() * (max - min) + min);
        }
    }
}
