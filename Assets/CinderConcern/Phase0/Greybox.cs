using UnityEngine;

namespace CinderConcern.Phase0
{
    public static class Greybox
    {
        static Shader shader;

        public static GameObject Cube(string name, Vector3 position, Vector3 scale, Color color)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = position;
            go.transform.localScale = scale;
            Paint(go, color);
            return go;
        }

        public static void Paint(GameObject go, Color color)
        {
            var renderer = go.GetComponent<Renderer>();
            if (renderer == null)
                return;

            renderer.sharedMaterial = NewMaterial(color);
        }

        public static void SetColor(Renderer renderer, Color color)
        {
            if (renderer == null)
                return;

            Material material = renderer.material;
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            material.color = color;
        }

        static Material NewMaterial(Color color)
        {
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null)
                    shader = Shader.Find("Universal Render Pipeline/Unlit");
            }

            var material = new Material(shader);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", color);
            material.color = color;
            return material;
        }
    }
}
