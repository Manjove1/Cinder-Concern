using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public static class ShotAim
    {
        public static Vector3 Point(Vector3 origin, Vector3 forward, bool hit, Vector3 hitPoint, float airDistance)
        {
            if (hit)
                return hitPoint;

            Vector3 dir = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
            return origin + dir * airDistance;
        }
    }

    public static class ShotTracer
    {
        public static void Spawn(Vector3 from, Vector3 to, Color color)
        {
            Vector3 span = to - from;
            float length = span.magnitude;
            if (length < 0.05f)
                return;

            GameObject line = GameObject.CreatePrimitive(PrimitiveType.Cube);
            line.name = "Shot";
            line.transform.position = from + span * 0.5f;
            line.transform.rotation = Quaternion.LookRotation(span);
            line.transform.localScale = new Vector3(0.04f, 0.04f, length);
            Object.DestroyImmediate(line.GetComponent<Collider>());
            Greybox.Paint(line, color);
            line.AddComponent<OwnedMaterial>();
            Object.Destroy(line, 0.05f);
        }
    }

    sealed class OwnedMaterial : MonoBehaviour
    {
        void OnDestroy()
        {
            Renderer renderer = GetComponent<Renderer>();
            if (renderer == null)
                return;

            Material owned = renderer.sharedMaterial;
            renderer.sharedMaterial = null;
            if (owned != null)
                Destroy(owned);
        }
    }
}
