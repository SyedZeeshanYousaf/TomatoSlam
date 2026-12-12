using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace TomatoSlam
{
    /// <summary>Slow, dreamy camera drift for menu scenes (moves around where you placed the camera).</summary>
    public class MenuCameraDrift : MonoBehaviour
    {
        [Tooltip("How far the camera floats on each local axis (metres).")]
        public Vector3 amount = new Vector3(0.35f, 0.12f, 0.25f);
        [Tooltip("Gentle look-around, in degrees.")]
        public float lookAmount = 0.8f;
        [Tooltip("Cycles per minute.")]
        public float speed = 4f;

        Vector3 p0;
        Quaternion r0;

        void Start()
        {
            p0 = transform.position;
            r0 = transform.rotation;
        }

        void LateUpdate()
        {
            float t = Time.unscaledTime * speed / 60f * Mathf.PI * 2f;
            var local = new Vector3(Mathf.Sin(t) * amount.x, Mathf.Sin(t * 0.73f + 1.3f) * amount.y, Mathf.Sin(t * 0.51f + 0.4f) * amount.z);
            transform.position = p0 + r0 * local;
            transform.rotation = r0 * Quaternion.Euler(Mathf.Sin(t * 0.83f + 2f) * lookAmount * 0.5f, Mathf.Sin(t * 0.61f) * lookAmount, 0f);
        }
    }
}
