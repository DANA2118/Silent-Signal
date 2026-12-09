using System.Collections.Generic;
using UnityEngine;

namespace SilentSignal
{
    /// <summary>An authored grip: where one palm goes on a thing. Name the empty GripL or GripR, put it at the palm
    /// centre, point its blue (forward) axis along the fingers; the palm faces its -up (green points out of the back
    /// of the hand). PlayerHands prefers it over any computed grip.</summary>
    [DisallowMultipleComponent]
    public class HandGrip : MonoBehaviour
    {
        public enum Pose { Auto, Grip, Pinch, Flat, Cradle }

        public bool leftHand;
        [Tooltip("Auto keeps whatever shape the interaction asks for.")]
        public Pose pose = Pose.Auto;

        static readonly List<HandGrip> all = new List<HandGrip>();

        void Reset() => SideFromName();
        void Awake() => SideFromName();
        void OnEnable() { all.Add(this); }
        void OnDisable() { all.Remove(this); }

        void SideFromName()
        {
            if (name == "GripL") leftHand = true;
            else if (name == "GripR") leftHand = false;
        }

        public static HandGrip Find(bool leftHand, Vector3 near, float radius)
        {
            HandGrip best = null;
            float bestSqr = radius * radius;
            foreach (HandGrip g in all)
            {
                if (g.leftHand != leftHand) continue;
                float d = (g.transform.position - near).sqrMagnitude;
                if (d <= bestSqr) { best = g; bestSqr = d; }
            }
            return best;
        }

        public HandShape Shape(HandShape asked) => pose switch
        {
            Pose.Grip => HandShape.Grip,
            Pose.Pinch => HandShape.Pinch,
            Pose.Flat => HandShape.Flat,
            Pose.Cradle => HandShape.Cradle,
            _ => asked
        };

        void OnDrawGizmos()
        {
            Vector3 p = transform.position, f = transform.forward, u = transform.up;
            Vector3 across = transform.right * 0.04f;
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(p, p + f * 0.1f);                 // fingers
            Gizmos.color = Color.red;
            Gizmos.DrawLine(p - across, p + across);          // knuckle line
            Gizmos.color = Color.green;
            Gizmos.DrawLine(p, p + u * 0.05f);                // back of the hand
            Gizmos.color = leftHand ? Color.cyan : Color.yellow;
            Vector3 a = p - across - f * 0.045f, b = p + across - f * 0.045f, c = p + across + f * 0.045f, d = p - across + f * 0.045f;
            Gizmos.DrawLine(a, b); Gizmos.DrawLine(b, c); Gizmos.DrawLine(c, d); Gizmos.DrawLine(d, a);
        }
    }
}
