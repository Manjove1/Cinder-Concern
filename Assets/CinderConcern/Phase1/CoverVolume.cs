using UnityEngine;

namespace CinderConcern.Phase1
{
    /// <summary>
    /// Solid geometry the existing sight ray treats as opaque.
    /// Enemies do not query it, path to it, or take a state from it.
    /// </summary>
    public sealed class CoverVolume : MonoBehaviour
    {
        public static void Mark(GameObject host)
        {
            if (host == null || host.GetComponent<CoverVolume>() != null)
                return;

            host.AddComponent<CoverVolume>();
        }
    }
}
