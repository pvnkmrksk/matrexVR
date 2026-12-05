using System.Collections.Generic;
using UnityEngine;

public enum SpawnGridType
{
    Hexagonal,
    Manhattan,
    Random
}

/// <summary>Spawns and manages moving bands of discrete stimulus instances with optional periodic wrapping.</summary>
public class BandSpawner : MonoBehaviour
{
    private readonly List<GameObject> ownedInstances = new List<GameObject>();
    public IReadOnlyList<GameObject> Instances => ownedInstances;

    public void ClearInstances()
    {
        foreach (GameObject instance in ownedInstances)
            if (instance != null) { instance.SetActive(false); Destroy(instance); }
        ownedInstances.Clear();
    }

    private void OnDestroy() => ClearInstances();

    public GameObject instancePrefab;

    [Header("Orientation")]
    [Tooltip("Mean heading direction in degrees. Note: Unity's polar coordinate system uses left-handed coordinates.")]
    public float mu = 0f;
    [Tooltip("Coherence or order parameter, close to 0 means random orientation, 100000 means no randomization.")]
    public float kappa = 100000f;

    [Header("Movement")]
    [Tooltip("Speed of the instances in centimeters per second.")]
    public float speed = 2f;
    [Tooltip("If true, the boundary will move with the animal's position.")]
    public bool lockBoundaryWithAnimalPosition = false;
    [Tooltip("If true, the agents will move with the animal's position.")]
    public bool lockAgentWithAnimalPosition = false;
    [Tooltip("Custom transform to use as the reference for position locking.")]
    public Transform customParentTransform;

    private Vector3 initialOffset;
    private readonly List<Vector3> spawnPositions = new List<Vector3>();

    [Header("Visibility")]
    [Tooltip("Agent Invisible Duration in seconds.")]
    public float visibleOffDuration = 0f;
    [Tooltip("Agent Visible Duration in seconds.")]
    public float visibleOnDuration = 1f;

    [Header("Others")]
    public int vrIndex = 0;

    [Header("Boundary & Spawn Area Parameters")]
    [Tooltip("Pattern of the spawn grid.")]
    public SpawnGridType gridType = SpawnGridType.Random;
    [Tooltip("Boundary Width in centimeters.")]
    public float boundaryLengthX = 24f;
    [Tooltip("Boundary Length in centimeters.")]
    public float boundaryLengthZ = 52f;
    [Tooltip("Width of the spawn area in centimeters.")]
    public float spawnLengthX = 24f;
    [Tooltip("Length of the spawn area in centimeters.")]
    public float spawnLengthZ = 52f;
    [Tooltip("Rotation angle in degrees around the Y-axis for both spawn and boundary areas.")]
    public float rotationAngle = 0f;
    [Tooltip("If true, prioritize exact numberOfInstances even on Hexagonal or Manhattan grids.")]
    public bool prioritizeNumbers = false;

    [HideInInspector] public int numberOfInstances = 32;
    [HideInInspector] public float hexRadius = 1f;
    [HideInInspector] public float sectionLengthZ = 1f;
    [HideInInspector] public float sectionLengthX = 1f;

    private Quaternion areaRotation;
    private static int globalInstanceCounter = 0;
    private int localInstanceCounter = 0;

    private void Start()
    {
        using (ExperimentRandom.ScopeFor(this, "band-initialization"))
        {
            SetupInitialTransform();
            areaRotation = Quaternion.Euler(0, rotationAngle, 0);
            spawnPositions.Clear();
            GenerateSpawnPositions();
            SpawnInstances();
        }
    }

    private void SetupInitialTransform()
    {
        if ((lockBoundaryWithAnimalPosition || lockAgentWithAnimalPosition) && customParentTransform != null)
            initialOffset = transform.position - customParentTransform.position;
    }

    private void Update()
    {
        if ((lockBoundaryWithAnimalPosition || lockAgentWithAnimalPosition) && customParentTransform != null)
        {
            UpdateTransform();
            if (lockBoundaryWithAnimalPosition)
                UpdateBoundaryCenter();
        }
    }

    private void UpdateTransform()
    {
        transform.position = customParentTransform.position + initialOffset;
    }

    private void UpdateBoundaryCenter()
    {
        Vector3 center = transform.position;
        PeriodicBoundary[] boundaries = GetComponentsInChildren<PeriodicBoundary>();
        foreach (PeriodicBoundary boundary in boundaries)
            boundary.boundaryCenter = center;
    }

    private void GenerateSpawnPositions()
    {
        switch (gridType)
        {
            case SpawnGridType.Hexagonal:
                GenerateHexagonalGrid();
                break;
            case SpawnGridType.Manhattan:
                GenerateManhattanGrid();
                break;
            case SpawnGridType.Random:
                GenerateRandomPositions();
                break;
        }
    }

    private void GenerateHexagonalGrid()
    {
        float radius = Mathf.Max(0.001f, hexRadius);
        float horizontalDistance = radius * 2f;
        float verticalDistance = radius * Mathf.Sqrt(3f);

        int columns = Mathf.Max(0, Mathf.FloorToInt(spawnLengthX / horizontalDistance));
        int rows = Mathf.Max(0, Mathf.FloorToInt(spawnLengthZ / verticalDistance));
        Vector3 initialSpawnerPosition = transform.position;

        for (int row = 0; row < rows; row++)
        {
            for (int col = 0; col < columns; col++)
            {
                float xPos = col * horizontalDistance + ((row % 2 == 0) ? 0 : radius) - spawnLengthX / 2f;
                float zPos = row * verticalDistance - spawnLengthZ / 2f;
                Vector3 position = areaRotation * new Vector3(xPos, 0f, zPos) + initialSpawnerPosition;
                spawnPositions.Add(position);
            }
        }

        if (!prioritizeNumbers)
            numberOfInstances = spawnPositions.Count;
        else
            EnsurePositionCapacity(Mathf.Max(0, numberOfInstances));
    }

    private void GenerateManhattanGrid()
    {
        float sx = Mathf.Max(0.001f, sectionLengthX);
        float sz = Mathf.Max(0.001f, sectionLengthZ);
        int cols = Mathf.Max(0, Mathf.FloorToInt(spawnLengthX / sx));
        int rows = Mathf.Max(0, Mathf.FloorToInt(spawnLengthZ / sz));
        Vector3 initialSpawnerPosition = transform.position;

        for (int x = 0; x < cols; x++)
        {
            for (int y = 0; y < rows; y++)
            {
                float posX = -spawnLengthX / 2f + (x + 0.5f) * sx;
                float posZ = -spawnLengthZ / 2f + (y + 0.5f) * sz;
                Vector3 position = areaRotation * new Vector3(posX, 0f, posZ) + initialSpawnerPosition;
                spawnPositions.Add(position);
            }
        }

        if (!prioritizeNumbers)
            numberOfInstances = spawnPositions.Count;
        else
            EnsurePositionCapacity(Mathf.Max(0, numberOfInstances));
    }

    private void GenerateRandomPositions()
    {
        Vector3 initialSpawnerPosition = transform.position;
        int target = Mathf.Max(0, numberOfInstances);

        if (prioritizeNumbers && target == 1)
        {
            spawnPositions.Add(initialSpawnerPosition);
        }
        else
        {
            for (int i = 0; i < target; i++)
            {
                float posX = Random.Range(-spawnLengthX / 2f, spawnLengthX / 2f);
                float posZ = Random.Range(-spawnLengthZ / 2f, spawnLengthZ / 2f);
                Vector3 position = areaRotation * new Vector3(posX, 0f, posZ) + initialSpawnerPosition;
                spawnPositions.Add(position);
            }
        }
    }

    private void EnsurePositionCapacity(int requiredCount)
    {
        if (spawnPositions.Count >= requiredCount) return;
        Vector3 initialSpawnerPosition = transform.position;
        while (spawnPositions.Count < requiredCount)
        {
            float posX = Random.Range(-spawnLengthX / 2f, spawnLengthX / 2f);
            float posZ = Random.Range(-spawnLengthZ / 2f, spawnLengthZ / 2f);
            spawnPositions.Add(areaRotation * new Vector3(posX, 0f, posZ) + initialSpawnerPosition);
        }
    }

    public void SpawnInstances()
    {
        if (instancePrefab == null) return;
        int instancesToSpawn = prioritizeNumbers
            ? Mathf.Max(0, numberOfInstances)
            : spawnPositions.Count;

        EnsurePositionCapacity(instancesToSpawn);
        int parentLayer = gameObject.layer;

        for (int i = 0; i < instancesToSpawn; i++)
        {
            Vector3 position = spawnPositions[i];
            GameObject instance = Instantiate(
                instancePrefab,
                position,
                Quaternion.identity,
                lockAgentWithAnimalPosition ? transform : null);

            ownedInstances.Add(instance);
            SetLayerRecursively(instance, parentLayer);

            instance.name = $"{instancePrefab.name}_{gameObject.name}_{globalInstanceCounter:D6}";
            globalInstanceCounter++;
            localInstanceCounter++;

            float orientation = GenerateVanMisesRotation(mu, kappa);
            instance.transform.rotation = Quaternion.Euler(0f, orientation + 90f, 0f);
            SetupInstanceComponents(instance, orientation + 90f);
        }

        UpdateBoundaryCenter();
    }

    private void SetupInstanceComponents(GameObject instance, float orientation)
    {
        DirectionalMovement movement = instance.AddComponent<DirectionalMovement>();
        movement.SetSpeed(speed);
        movement.SetDirection(orientation);

        VisibilityScript visibility = instance.AddComponent<VisibilityScript>();
        visibility.visibleOffDuration = visibleOffDuration;
        visibility.visibleOnDuration = visibleOnDuration;
        visibility.phaseOffset = Random.Range(0f, visibleOffDuration + visibleOnDuration);

        PeriodicBoundary boundary = instance.AddComponent<PeriodicBoundary>();
        boundary.boundaryLengthX = boundaryLengthX;
        boundary.boundaryLengthZ = boundaryLengthZ;
        boundary.boundaryRotation = rotationAngle;

        if (lockBoundaryWithAnimalPosition && customParentTransform != null)
        {
            boundary.moveWithTransform = true;
            boundary.targetTransform = customParentTransform;
            boundary.boundaryCenter = customParentTransform.position;
        }
    }

    private float GenerateVanMisesRotation(float muAngle, float kappaValue)
    {
        if (kappaValue <= 0) kappaValue = 0.0001f;
        else if (kappaValue >= 10000) return -1f * muAngle;

        float angle = VanMisesDistribution.Generate(Mathf.Deg2Rad * -1f * muAngle, kappaValue);
        return angle * Mathf.Rad2Deg;
    }

    private void SetLayerRecursively(GameObject obj, int layer)
    {
        obj.layer = layer;
        foreach (Transform child in obj.transform)
            SetLayerRecursively(child.gameObject, layer);
    }
}
