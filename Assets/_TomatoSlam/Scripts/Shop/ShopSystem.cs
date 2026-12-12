using System;
using UnityEngine;

namespace TomatoSlam
{
    /// <summary>
    /// Uncle Fumy's tomato shop rules: 1 kg = 10 tomatoes = $1.
    /// Bought tomatoes go into a saved stock. The stock is added to the player's tomatoes at the start of the next match.
    /// Money comes from <see cref="CashSystem"/> (the prize-money wallet).
    /// </summary>
    public static class ShopSystem
    {
        // ---- editable shop numbers
        public const int TomatoesPerKg = 10;
        public const int PricePerKg = 1;
        public const int MaxKg = 99;

        const string StockKey = "TomatoSlam.TomatoStock";

        public enum BuyResult { Ok, NotEnoughCash, BadAmount }

        /// <summary>Tomatoes bought in the shop and not used yet.</summary>
        public static int Stock => PlayerPrefs.GetInt(StockKey, 0);

        public static int CostFor(int kg) => kg * PricePerKg;
        public static int TomatoesFor(int kg) => kg * TomatoesPerKg;

        /// <summary>Checks the cash, takes the money and adds the tomatoes to the stock.</summary>
        public static BuyResult TryBuy(int kg)
        {
            if (kg < 1 || kg > MaxKg) return BuyResult.BadAmount;
            if (!CashSystem.TrySpend(CostFor(kg))) return BuyResult.NotEnoughCash;

            PlayerPrefs.SetInt(StockKey, Stock + TomatoesFor(kg));
            PlayerPrefs.Save();
            return BuyResult.Ok;
        }

        /// <summary>Hands the whole stock to a match (and empties it). Returns 0 when there is none.</summary>
        public static int TakeStock()
        {
            int s = Stock;
            if (s > 0)
            {
                PlayerPrefs.SetInt(StockKey, 0);
                PlayerPrefs.Save();
            }
            return s;
        }
    }

    /// <summary>The camera shots of the shop scene.</summary>
    public enum ShopShot { Wide, WalkIn, BoyFace, UncleFace, OverShoulder, Exit }

    /// <summary>
    /// Moves the shop camera between shots. The Cinemachine version (own assembly, only compiled when the package is
    /// installed) uses one CinemachineCamera per shot and the brain's Ease In Out blends. Without Cinemachine,
    /// <see cref="CodeShopCamera"/> does the same thing by code.
    /// </summary>
    public interface IShopCamera
    {
        void Init(Camera camera);
        /// <summary>True when the scene has a hand-placed camera for this shot (then the shop scene does not move it).</summary>
        bool TryGetAuthored(ShopShot shot, out Vector3 position, out Quaternion rotation);
        /// <summary>Where a shot's camera is. Call every frame for moving shots (walk-in, exit). fov &lt;= 0 keeps the lens.</summary>
        void SetPose(ShopShot shot, Vector3 position, Quaternion rotation, float fov);
        /// <summary>Makes a shot live. blend = 0 is a hard cut, otherwise an Ease In Out blend of that many seconds.</summary>
        void Show(ShopShot shot, float blend);
        /// <summary>Called once per frame (LateUpdate) after the poses were set.</summary>
        void Tick(float deltaTime);
    }

    /// <summary>The Cinemachine assembly registers its camera here. When it is missing the shop uses <see cref="CodeShopCamera"/>.</summary>
    public static class ShopCameraFactory
    {
        public static Func<IShopCamera> Create;
        /// <summary>Editor only: builds the scene cameras ("Shop Cameras"). Set by the Cinemachine assembly.</summary>
        public static Action<ShopCameraBake> Bake;
    }

    /// <summary>What the edit-mode camera builder needs: the main camera, the boy, and a starting pose per shot.</summary>
    public struct ShopCameraBake
    {
        public Camera Camera;
        public Transform Boy, BoyHead;
        public float HeadHeight;
        public Vector3[] Positions;    // indexed by ShopShot
        public Quaternion[] Rotations;
        public float[] Fovs;
    }

    /// <summary>Fallback when Cinemachine is not installed: same shots, same eased blends, no allocations per frame.</summary>
    public class CodeShopCamera : IShopCamera
    {
        const int Count = 6;
        readonly Vector3[] pos = new Vector3[Count];
        readonly Quaternion[] rot = new Quaternion[Count];
        readonly float[] fov = new float[Count];
        Camera cam;
        int live = -1;
        Vector3 fromPos;
        Quaternion fromRot;
        float fromFov, blendTime, blendLength;

        public void Init(Camera camera)
        {
            cam = camera;
            for (int i = 0; i < Count; i++)
            {
                pos[i] = camera.transform.position;
                rot[i] = camera.transform.rotation;
                fov[i] = camera.fieldOfView;
            }
        }

        public bool TryGetAuthored(ShopShot shot, out Vector3 position, out Quaternion rotation)
        {
            position = default(Vector3);
            rotation = Quaternion.identity;
            return false;
        }

        public void SetPose(ShopShot shot, Vector3 position, Quaternion rotation, float fieldOfView)
        {
            int i = (int)shot;
            pos[i] = position;
            rot[i] = rotation;
            if (fieldOfView > 0f) fov[i] = fieldOfView;
        }

        public void Show(ShopShot shot, float blend)
        {
            int i = (int)shot;
            if (i == live || cam == null) return;
            fromPos = cam.transform.position;
            fromRot = cam.transform.rotation;
            fromFov = cam.fieldOfView;
            live = i;
            blendTime = 0f;
            blendLength = Mathf.Max(0f, blend);
            if (blendLength <= 0f) Apply(1f);
        }

        public void Tick(float deltaTime)
        {
            if (live < 0 || cam == null) return;
            blendTime += deltaTime;
            float k = blendLength <= 0f ? 1f : Mathf.Clamp01(blendTime / blendLength);
            Apply(k * k * (3f - 2f * k)); // ease in out
        }

        void Apply(float k)
        {
            cam.transform.SetPositionAndRotation(Vector3.Lerp(fromPos, pos[live], k), Quaternion.Slerp(fromRot, rot[live], k));
            cam.fieldOfView = Mathf.Lerp(fromFov, fov[live], k);
        }
    }
}
