
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class HighContrastOutlines : MonoBehaviour
{
    [Header("Master Control")]
    public bool masterEnable = true;

    [Header("Individual Controls")]
    public bool outlineCells = true;
    public bool outlineTiles = true;
    public bool outlineTicks = true;

    [Header("Automatic Contrast")]
    public bool autoCellContrast = false;

    [Header("Relative Outline Thickness")]
    [Range(0.001f, 0.05f)]
    public float cellWidth = 0.006f;

    [Range(0.001f, 0.05f)]
    public float tileWidth = 0.012f;

    [Range(0.01f, 0.4f)]
    public float tickWidth = 0.12f;

    [Header("Outline Colors")]
    public Color cellColor = Color.white;
    public Color lightTileOutline = Color.black;
    public Color darkTileOutline = Color.white;

    [Header("Advanced")]
    [Range(0.0001f, 0.02f)]
    public float surfaceOffset = 0.001f;

    [Range(0.1f, 2f)]
    public float refreshInterval = 0.5f;

    private enum Kind
    {
        Cell,
        Tile,
        Tick
    }

    private class Entry
    {
        public Component target;
        public MeshFilter source;
        public Mesh sourceAsset;
        public GameObject visual;
        public Mesh borderMesh;
        public MeshRenderer renderer;

        public float lastWidth = -1f;
        public float lastOffset = -1f;
    }

    private readonly Dictionary<int, Entry> entries =
        new Dictionary<int, Entry>();

    private readonly MaterialPropertyBlock colorProbe =
        new MaterialPropertyBlock();

    private Material cellMaterial;
    private Material lightMaterial;
    private Material darkMaterial;

    private Coroutine refreshCoroutine;

    private void Awake()
    {
        Shader shader = Shader.Find(
            "Universal Render Pipeline/Unlit"
        );

        if (shader == null)
            shader = Shader.Find("Unlit/Color");

        if (shader == null)
        {
            Debug.LogError(
                "HighContrastOutlines: Unlit shader not found.",
                this
            );

            enabled = false;
            return;
        }

        cellMaterial = CreateMaterial(shader, cellColor);
        lightMaterial = CreateMaterial(shader, lightTileOutline);
        darkMaterial = CreateMaterial(shader, darkTileOutline);
    }

    private Material CreateMaterial(Shader shader, Color color)
    {
        Material material = new Material(shader);
        material.name = "HighContrast_Runtime";

        SetMaterialColor(material, color);
        return material;
    }

    private static void SetMaterialColor(Material material, Color color)
    {
        if (material == null)
            return;

        if (material.HasProperty("_BaseColor"))
            material.SetColor("_BaseColor", color);

        if (material.HasProperty("_Color"))
            material.SetColor("_Color", color);
    }

    private void OnEnable()
    {
        if (Application.isPlaying)
            refreshCoroutine = StartCoroutine(RefreshLoop());
    }

    private IEnumerator RefreshLoop()
    {
        yield return null;

        while (true)
        {
            Refresh();

            yield return new WaitForSecondsRealtime(
                Mathf.Max(refreshInterval, 0.1f)
            );
        }
    }

    private void Refresh()
    {
        SetMaterialColor(cellMaterial, cellColor);
        SetMaterialColor(lightMaterial, lightTileOutline);
        SetMaterialColor(darkMaterial, darkTileOutline);

        RefreshCells();
        RefreshTiles();
        RefreshTicks();
        Cleanup();
    }

    private void RefreshCells()
    {
        BoardSpace[] cells =
            FindObjectsByType<BoardSpace>(
                FindObjectsSortMode.None
            );

        Dictionary<Vector2Int, BoardSpace> grid =
            new Dictionary<Vector2Int, BoardSpace>();

        foreach (BoardSpace cell in cells)
        {
            if (cell != null)
            {
                grid[new Vector2Int(cell.Row, cell.Column)] = cell;
            }
        }

        foreach (BoardSpace cell in cells)
        {
            if (cell == null)
                continue;

            Material material = cellMaterial;

            if (autoCellContrast)
                material = ChooseCellMaterial(cell, grid);

            Apply(
                cell,
                Kind.Cell,
                masterEnable && outlineCells,
                cellWidth,
                material
            );
        }
    }

    private void RefreshTiles()
    {
        TileView[] tiles =
            FindObjectsByType<TileView>(
                FindObjectsSortMode.None
            );

        foreach (TileView tile in tiles)
        {
            if (tile == null)
                continue;

            // White tile -> black outline.
            // Black tile -> white outline.
            Material material =
                tile.Owner == PlayerId.Player1
                    ? lightMaterial
                    : darkMaterial;

            Apply(
                tile,
                Kind.Tile,
                masterEnable && outlineTiles,
                tileWidth,
                material
            );
        }
    }

    private void RefreshTicks()
    {
        TickView[] ticks =
            FindObjectsByType<TickView>(
                FindObjectsSortMode.None
            );

        foreach (TickView tick in ticks)
        {
            if (tick == null)
                continue;

            TileView parent =
                tick.GetComponentInParent<TileView>();

            Material material = cellMaterial;

            if (parent != null)
            {
                material =
                    parent.Owner == PlayerId.Player1
                        ? lightMaterial
                        : darkMaterial;
            }

            Apply(
                tick,
                Kind.Tick,
                masterEnable && outlineTicks,
                tickWidth,
                material
            );
        }
    }

    private Material ChooseCellMaterial(
        BoardSpace cell,
        Dictionary<Vector2Int, BoardSpace> grid)
    {
        float blackScore = float.MaxValue;
        float whiteScore = float.MaxValue;

        ScoreCell(cell, ref blackScore, ref whiteScore);

        Vector2Int p = new Vector2Int(cell.Row, cell.Column);

        Vector2Int[] neighbors =
        {
            p + Vector2Int.up,
            p + Vector2Int.down,
            p + Vector2Int.left,
            p + Vector2Int.right
        };

        foreach (Vector2Int neighbor in neighbors)
        {
            if (grid.TryGetValue(neighbor, out BoardSpace other))
                ScoreCell(other, ref blackScore, ref whiteScore);
        }

        // Choose the color with the better worst-case contrast
        // against the cell and its adjacent cells.
        return blackScore > whiteScore
            ? lightMaterial
            : darkMaterial;
    }

    private void ScoreCell(
        BoardSpace cell,
        ref float blackScore,
        ref float whiteScore)
    {
        MeshFilter source = FindSourceMesh(cell);

        if (source == null)
            return;

        Renderer renderer = source.GetComponent<Renderer>();

        Color background = ReadRendererColor(renderer);

        blackScore = Mathf.Min(
            blackScore,
            ContrastRatio(Color.black, background)
        );

        whiteScore = Mathf.Min(
            whiteScore,
            ContrastRatio(Color.white, background)
        );
    }

    private Color ReadRendererColor(Renderer renderer)
    {
        if (renderer == null)
            return Color.gray;

        colorProbe.Clear();
        renderer.GetPropertyBlock(colorProbe);

        Color color = colorProbe.GetColor("_BaseColor");

        if (color.a > 0.001f)
            return color;

        color = colorProbe.GetColor("_Color");

        if (color.a > 0.001f)
            return color;

        Material material = renderer.sharedMaterial;

        if (material == null)
            return Color.gray;

        if (material.HasProperty("_BaseColor"))
            return material.GetColor("_BaseColor");

        if (material.HasProperty("_Color"))
            return material.GetColor("_Color");

        return Color.gray;
    }

    private static float LinearChannel(float value)
    {
        value = Mathf.Clamp01(value);

        return value <= 0.04045f
            ? value / 12.92f
            : Mathf.Pow((value + 0.055f) / 1.055f, 2.4f);
    }

    private static float Luminance(Color color)
    {
        return
            0.2126f * LinearChannel(color.r) +
            0.7152f * LinearChannel(color.g) +
            0.0722f * LinearChannel(color.b);
    }

    private static float ContrastRatio(Color a, Color b)
    {
        float l1 = Luminance(a);
        float l2 = Luminance(b);

        float lighter = Mathf.Max(l1, l2);
        float darker = Mathf.Min(l1, l2);

        return (lighter + 0.05f) / (darker + 0.05f);
    }

    private void Apply(
        Component target,
        Kind kind,
        bool visible,
        float width,
        Material material)
    {
        int id = target.GetInstanceID();

        if (!entries.TryGetValue(id, out Entry entry))
        {
            if (!visible)
                return;

            MeshFilter source = FindSourceMesh(target);

            if (source == null)
                return;

            entry = CreateEntry(target, source);
            entries.Add(id, entry);
        }

        if (entry.source == null || entry.renderer == null)
            return;

        entry.renderer.enabled = visible;

        if (!visible)
            return;

        entry.renderer.sharedMaterial = material;

        if (entry.lastWidth != width ||
            entry.lastOffset != surfaceOffset ||
            entry.sourceAsset != entry.source.sharedMesh)
        {
            BuildBorder(entry, kind, width);

            entry.lastWidth = width;
            entry.lastOffset = surfaceOffset;
            entry.sourceAsset = entry.source.sharedMesh;
        }
    }

    private MeshFilter FindSourceMesh(Component target)
    {
        MeshFilter direct = target.GetComponent<MeshFilter>();

        if (direct != null && direct.sharedMesh != null)
            return direct;

        MeshFilter[] children =
            target.GetComponentsInChildren<MeshFilter>(true);

        foreach (MeshFilter filter in children)
        {
            if (filter == null || filter.sharedMesh == null)
                continue;

            if (filter.name.StartsWith("__HC_"))
                continue;

            if (target is TileView &&
                filter.GetComponentInParent<TickView>() != null)
                continue;

            return filter;
        }

        return null;
    }

    private Entry CreateEntry(Component target, MeshFilter source)
    {
        GameObject visual = new GameObject("__HC_Outline");

        visual.transform.SetParent(source.transform, false);
        visual.transform.localPosition = Vector3.zero;
        visual.transform.localRotation = Quaternion.identity;
        visual.transform.localScale = Vector3.one;

        Mesh mesh = new Mesh();
        mesh.name = "HighContrast_Border";
        mesh.MarkDynamic();

        MeshFilter filter = visual.AddComponent<MeshFilter>();
        filter.sharedMesh = mesh;

        MeshRenderer renderer = visual.AddComponent<MeshRenderer>();
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;

        return new Entry
        {
            target = target,
            source = source,
            visual = visual,
            borderMesh = mesh,
            renderer = renderer
        };
    }

    private void BuildBorder(Entry entry, Kind kind, float ratio)
    {
        Bounds b = entry.source.sharedMesh.bounds;
        Vector3 scale = entry.source.transform.lossyScale;

        float sx = Mathf.Max(Mathf.Abs(scale.x), 0.0001f);
        float sy = Mathf.Max(Mathf.Abs(scale.y), 0.0001f);
        float sz = Mathf.Max(Mathf.Abs(scale.z), 0.0001f);

        float shortSide = Mathf.Min(
            b.size.x * sx,
            b.size.z * sz
        );

        float worldWidth = shortSide * ratio;
        float dx = worldWidth / sx;
        float dz = worldWidth / sz;

        dx = Mathf.Min(dx, b.size.x * 0.4f);
        dz = Mathf.Min(dz, b.size.z * 0.4f);

        // Lift the border slightly to avoid depth fighting.
        float y = b.max.y + surfaceOffset / sy;

        bool outside = kind != Kind.Cell;

        float outerX0 = outside ? b.min.x - dx : b.min.x;
        float outerX1 = outside ? b.max.x + dx : b.max.x;
        float outerZ0 = outside ? b.min.z - dz : b.min.z;
        float outerZ1 = outside ? b.max.z + dz : b.max.z;

        float innerX0 = outside ? b.min.x : b.min.x + dx;
        float innerX1 = outside ? b.max.x : b.max.x - dx;
        float innerZ0 = outside ? b.min.z : b.min.z + dz;
        float innerZ1 = outside ? b.max.z : b.max.z - dz;

        List<Vector3> vertices = new List<Vector3>(16);
        List<int> triangles = new List<int>(48);

        // Four strips forming one continuous top-face outline.
        AddRect(
            vertices, triangles,
            outerX0, outerZ0, innerX0, outerZ1, y
        );

        AddRect(
            vertices, triangles,
            innerX1, outerZ0, outerX1, outerZ1, y
        );

        AddRect(
            vertices, triangles,
            innerX0, innerZ1, innerX1, outerZ1, y
        );

        AddRect(
            vertices, triangles,
            innerX0, outerZ0, innerX1, innerZ0, y
        );

        Mesh mesh = entry.borderMesh;
        mesh.Clear();
        mesh.SetVertices(vertices);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateBounds();
    }

    private static void AddRect(
        List<Vector3> vertices,
        List<int> triangles,
        float x0, float z0,
        float x1, float z1,
        float y)
    {
        int start = vertices.Count;

        vertices.Add(new Vector3(x0, y, z0));
        vertices.Add(new Vector3(x0, y, z1));
        vertices.Add(new Vector3(x1, y, z1));
        vertices.Add(new Vector3(x1, y, z0));

        // Front-facing triangles.
        triangles.Add(start);
        triangles.Add(start + 1);
        triangles.Add(start + 2);

        triangles.Add(start);
        triangles.Add(start + 2);
        triangles.Add(start + 3);

        // Back-facing triangles.
        triangles.Add(start + 2);
        triangles.Add(start + 1);
        triangles.Add(start);

        triangles.Add(start + 3);
        triangles.Add(start + 2);
        triangles.Add(start);
    }

    private void Cleanup()
    {
        List<int> remove = new List<int>();

        foreach (KeyValuePair<int, Entry> item in entries)
        {
            Entry entry = item.Value;

            if (entry.target != null &&
                entry.source != null &&
                entry.renderer != null)
                continue;

            if (entry.visual != null)
                Destroy(entry.visual);

            if (entry.borderMesh != null)
                Destroy(entry.borderMesh);

            remove.Add(item.Key);
        }

        foreach (int id in remove)
            entries.Remove(id);
    }

    private void OnDisable()
    {
        if (refreshCoroutine != null)
        {
            StopCoroutine(refreshCoroutine);
            refreshCoroutine = null;
        }

        foreach (Entry entry in entries.Values)
        {
            if (entry.renderer != null)
                entry.renderer.enabled = false;
        }
    }

    private void OnDestroy()
    {
        foreach (Entry entry in entries.Values)
        {
            if (entry.visual != null)
                Destroy(entry.visual);

            if (entry.borderMesh != null)
                Destroy(entry.borderMesh);
        }

        entries.Clear();

        if (cellMaterial != null)
            Destroy(cellMaterial);

        if (lightMaterial != null)
            Destroy(lightMaterial);

        if (darkMaterial != null)
            Destroy(darkMaterial);
    }
}
