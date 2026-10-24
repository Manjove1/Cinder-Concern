using CinderConcern.Phase0;
using UnityEngine;

namespace CinderConcern.Phase1
{
    public static class HitFeedback
    {
        public static void Impact(Vector3 point)
        {
            Shake(CombatTuning.ImpactShake);
            HitClick.Play(point);
        }

        public static void Hurt(Vector3 point)
        {
            Shake(CombatTuning.HurtShake);
            HitClick.Play(point);
        }

        static void Shake(float amplitude)
        {
            AimCameraRig rig = Object.FindAnyObjectByType<AimCameraRig>();
            if (rig != null)
                rig.AddShake(amplitude);
        }
    }

    static class HitClick
    {
        static AudioClip clip;

        public static void Play(Vector3 point)
        {
            if (clip == null)
                clip = Build();
            AudioSource.PlayClipAtPoint(clip, point, 0.7f);
        }

        static AudioClip Build()
        {
            const int rate = 44100;
            int samples = rate / 20;
            AudioClip built = AudioClip.Create("HitClickStub", samples, 1, rate, false);
            float[] data = new float[samples];
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float env = 1f - (i / (float)samples);
                env *= env;
                data[i] = Mathf.Sin(2f * Mathf.PI * 880f * t) * env * 0.6f;
            }

            built.SetData(data, 0);
            return built;
        }
    }
}
