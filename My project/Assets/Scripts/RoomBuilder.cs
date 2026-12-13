using UnityEngine;

/// <summary>
/// Автоматически строит комнату: пол + 4 стены.
/// Прикрепи к любому пустому GameObject (например "RoomBuilder") и нажми Play —
/// комната создастся в рантайме. Можно также вызвать из редактора через контекстное меню.
/// </summary>
public class RoomBuilder : MonoBehaviour
{
    [Header("Размеры комнаты")]
    [Tooltip("Ширина комнаты по X")]
    public float width = 20f;

    [Tooltip("Глубина комнаты по Z")]
    public float depth = 20f;

    [Tooltip("Высота стен")]
    public float wallHeight = 5f;

    [Tooltip("Толщина стен")]
    public float wallThickness = 0.5f;

    [Header("Материалы (необязательно)")]
    public Material floorMaterial;
    public Material wallMaterial;

    void Awake()
    {
        BuildRoom();
    }

    /// <summary>Создаёт все элементы комнаты.</summary>
    public void BuildRoom()
    {
        // Удаляем старые элементы (если пересобираем)
        foreach (Transform child in transform)
            Destroy(child.gameObject);

        CreateFloor();
        CreateWalls();
    }

    private void CreateFloor()
    {
        CreateBox(
            name:      "Floor",
            position:  new Vector3(0f, -wallThickness / 2f, 0f),
            size:      new Vector3(width, wallThickness, depth),
            material:  floorMaterial
        );
    }

    private void CreateWalls()
    {
        float halfW = width / 2f;
        float halfD = depth / 2f;
        float wallY = wallHeight / 2f;

        // Передняя стена (Z+)
        CreateBox("Wall_Front",
            new Vector3(0f, wallY, halfD),
            new Vector3(width, wallHeight, wallThickness),
            wallMaterial);

        // Задняя стена (Z-)
        CreateBox("Wall_Back",
            new Vector3(0f, wallY, -halfD),
            new Vector3(width, wallHeight, wallThickness),
            wallMaterial);

        // Правая стена (X+)
        CreateBox("Wall_Right",
            new Vector3(halfW, wallY, 0f),
            new Vector3(wallThickness, wallHeight, depth),
            wallMaterial);

        // Левая стена (X-)
        CreateBox("Wall_Left",
            new Vector3(-halfW, wallY, 0f),
            new Vector3(wallThickness, wallHeight, depth),
            wallMaterial);
    }

    /// <summary>Вспомогательный метод: создаёт GameObject-куб с коллайдером и рендерером.</summary>
    private GameObject CreateBox(string name, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(transform, worldPositionStays: false);
        go.transform.localPosition = position;
        go.transform.localScale = size;

        if (material != null)
            go.GetComponent<Renderer>().material = material;

        return go;
    }
}
