using UnityEngine;

namespace IdeaBlock.Game
{
    /// <summary>The round table, the floor and the light. A virtual room, because the emulator has no real one to show.</summary>
    public static class Room
    {
        public static void Build(Transform parent)
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.62f, .68f, .68f);
            RenderSettings.ambientEquatorColor = new Color(.42f, .48f, .48f);
            RenderSettings.ambientGroundColor = new Color(.22f, .22f, .20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.05f, .16f, .18f);
            RenderSettings.fogStartDistance = 2.5f;
            RenderSettings.fogEndDistance = 9;

            var sun = new GameObject("Lamp").AddComponent<Light>();
            sun.transform.SetParent(parent);
            sun.transform.rotation = Quaternion.Euler(52, 28, 0);
            sun.type = LightType.Directional;
            sun.color = new Color(1, .94f, .84f);
            sun.intensity = 1.15f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .7f;

            float h = TowerPhysics.TableHeight, r = TowerPhysics.TableRadius;
            var top = Round(parent, "Table", new Vector3(0, h - .02f, 0), r, .04f, new Color(.13f, .40f, .42f));
            Object.Destroy(top.GetComponent<Collider>());
            top.AddComponent<MeshCollider>().convex = true;
            Object.Destroy(Round(parent, "Leg", new Vector3(0, (h - .04f) / 2, 0), .05f, h - .04f, new Color(.09f, .26f, .28f)).GetComponent<Collider>());
            Object.Destroy(Round(parent, "Base", new Vector3(0, .015f, 0), .26f, .03f, new Color(.09f, .26f, .28f)).GetComponent<Collider>());
            Object.Destroy(Round(parent, "Rug", new Vector3(0, .002f, 0), 1.5f, .004f, new Color(.16f, .36f, .37f)).GetComponent<Collider>());

            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            floor.transform.SetParent(parent);
            floor.transform.position = new Vector3(0, -.5f, 0);
            floor.transform.localScale = new Vector3(24, 1, 24);
            Paint(floor, new Color(.10f, .27f, .29f));
        }

        static GameObject Round(Transform parent, string name, Vector3 at, float radius, float height, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); // 2 tall and 1 wide until it is scaled
            go.name = name;
            go.transform.SetParent(parent);
            go.transform.position = at;
            go.transform.localScale = new Vector3(radius * 2, height / 2, radius * 2);
            Paint(go, color);
            return go;
        }

        static void Paint(GameObject go, Color color) =>
            go.GetComponent<Renderer>().material = new Material(Resources.Load<Material>("Materials/Wood")) { color = color };
    }
}
