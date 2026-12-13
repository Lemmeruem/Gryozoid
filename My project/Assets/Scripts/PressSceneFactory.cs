using UnityEngine;

/// <summary>
/// Создаёт начинку зала R3a «Пресс» (плиту, вентили, клин) поверх уже построенных стен.
/// Используется и Editor-меню, и авто-инициализацией PressTrialController в рантайме.
/// </summary>
public static class PressSceneFactory
{
    public static Color ApplyColor(GameObject go, Color color)
    {
        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            mat.color = color;
            rend.sharedMaterial = mat;
        }
        return color;
    }

    /// <summary>Внутренние границы зала по габаритам пола (с запасом на толщину стен).</summary>
    public static Bounds GetHallInnerBounds(Transform hall)
    {
        Transform floor = hall.Find("Floor");
        if (floor == null)
        {
            GameObject floorGo = GameObject.Find("Floor");
            if (floorGo != null && floorGo.transform.IsChildOf(hall))
                floor = floorGo.transform;
        }

        if (floor != null)
        {
            Renderer rend = floor.GetComponent<Renderer>();
            if (rend != null)
                return rend.bounds;
        }

        // Fallback: считаем от позиции зала.
        return new Bounds(hall.position, new Vector3(18f, 3.5f, 16f));
    }

    public static Transform CreateSlab(Transform hall, Bounds bounds)
    {
        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "PressCeilingSlab";
        slab.transform.SetParent(hall);
        slab.transform.position = new Vector3(bounds.center.x, 3.6f, bounds.center.z);
        slab.transform.localScale = new Vector3(bounds.size.x - 0.4f, 0.45f, bounds.size.z - 0.4f);
        ApplyColor(slab, new Color(0.12f, 0.13f, 0.15f));
        return slab.transform;
    }

    public static PressValve CreateValve(Transform hall, string name, Vector3 pos, int index)
    {
        var root = new GameObject(name);
        root.transform.SetParent(hall);
        root.transform.position = pos;

        var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stand.name = "Stand";
        stand.transform.SetParent(root.transform);
        stand.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        stand.transform.localScale = new Vector3(0.55f, 0.6f, 0.55f);
        ApplyColor(stand, new Color(0.35f, 0.35f, 0.4f));

        var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        wheel.name = "ValveWheel";
        wheel.transform.SetParent(root.transform);
        wheel.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        wheel.transform.localScale = new Vector3(0.9f, 0.08f, 0.9f);
        ApplyColor(wheel, new Color(0.8f, 0.2f, 0.15f));

        var indicatorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        indicatorGo.name = "PressureIndicator";
        indicatorGo.transform.SetParent(root.transform);
        indicatorGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
        indicatorGo.transform.localScale = new Vector3(0.35f, 0.22f, 0.12f);
        ApplyColor(indicatorGo, new Color(0.15f, 0.9f, 0.25f));

        var valve = root.AddComponent<PressValve>();
        valve.index = index;
        valve.indicator = indicatorGo.GetComponent<Renderer>();
        return valve;
    }

    public static PressCoreWedge CreateWedge(Transform hall, Bounds bounds)
    {
        var housingGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        housingGo.name = "PressCoreHousing";
        housingGo.transform.SetParent(hall);
        housingGo.transform.position = new Vector3(bounds.center.x, 1.1f, bounds.center.z);
        housingGo.transform.localScale = new Vector3(1.6f, 2.2f, 1.6f);
        ApplyColor(housingGo, new Color(0.3f, 0.32f, 0.36f));

        var wedgeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wedgeGo.name = "PressCoreWedge";
        wedgeGo.transform.SetParent(hall);
        wedgeGo.transform.position = new Vector3(bounds.center.x, 0.55f, bounds.center.z);
        wedgeGo.transform.localScale = new Vector3(1.0f, 1.1f, 1.0f);
        ApplyColor(wedgeGo, new Color(0.8f, 0.55f, 0.1f));

        var wedge = wedgeGo.AddComponent<PressCoreWedge>();
        wedge.housing = housingGo.transform;
        return wedge;
    }
}
