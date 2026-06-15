using UnityEngine;
using UnityEngine.Splines;
using System.Collections.Generic;
using Unity.Mathematics;
using Unity.IO.LowLevel.Unsafe;
public class Pathfinding : MonoBehaviour
{
    public int seed;
    int currentSeed;
    public Vector2 chosenStart;
    public Vector2 chosenEnd;
    public bool useChosenPath = false;
    System.Random prng;
    //distance between points
    public int pDist = 2;
    int currentMapSize;
    public SplineContainer splineContainer;
    private Vector3 terrainWorldPos;
    private Vector3 terrainSize;
    private Dictionary<Vector2, Vector2> parent = new Dictionary<Vector2, Vector2>();
    private Dictionary<Vector2, float> costFromOrigin = new Dictionary<Vector2, float>();
    private Terrain _terrain;
    public int slopeAvoidance;
    public int maxSteps = 5000;

    public float maxSlope = 0.4f;
    public float powerSlope;
    [Header("Road Deformation")]
    public float roadWidth = 4f;
    public float falloffMultiplier = 0.5f; 
    public float terrainDepth = 0f;        
    public int crossSamples = 20; 
    public void FindPath(float[] map, int mapSize, Terrain terrain, int numIterations = 1, bool resetSeed = false)
    {
        Vector2 start;
        Vector2 destination;
        resetSplineContainer(splineContainer);
        _terrain = terrain;
        if (resetSeed || prng == null || currentSeed != seed) {
            prng = new System.Random (seed);
            currentSeed = seed;
        }
        if(splineContainer == null)
        {
            Debug.Log("no splineContainer connected to the pathfinding component");
        }

        terrainWorldPos = terrain.transform.position;
        terrainSize = terrain.terrainData.size;

        for (int iteration = 0; iteration < numIterations; iteration++) {
            parent.Clear();
            costFromOrigin.Clear();
            if(useChosenPath)
            {
                start = chosenStart;
                destination = chosenEnd; 
                numIterations = 1;
            }
            else
            {
                start = new Vector2(prng.Next(0,mapSize - 1),prng.Next(0, mapSize -1));
                destination = new Vector2(prng.Next(0,mapSize - 1),prng.Next(0, mapSize -1));   
            }
            MinHeap<Vector2> openSet = new MinHeap<Vector2>();
            //List<Vector2> openSet = new List<Vector2>();
            HashSet<Vector2> closedSet = new HashSet<Vector2>();
            
            openSet.Enqueue(start, 0);
            costFromOrigin[start] = 0;
            bool found = false;
            int steps = 0;
            while(openSet.Count > 0)
            {
                Vector2 currentPos = openSet.Dequeue();

                if (closedSet.Contains(currentPos))
                continue;
                closedSet.Add(currentPos);

                if(Vector2.Distance(currentPos, destination) <= pDist)
                {
                    List<Vector2> path = RetracePath(start, currentPos);
                    CreateSplineFromPath(path,map,mapSize);
                    DeformTerrainAlongSplines();
                    found = true;
                    break;
                }
                if (steps++ > maxSteps)
                {
                    Debug.Log("steps exceded");
                    List<Vector2> path = RetracePath(start, currentPos);
                    CreateSplineFromPath(path,map,mapSize);
                    DeformTerrainAlongSplines();
                    break;
                }
                foreach(Vector2 neighbor in GetNeighbors(currentPos,mapSize))
                {
                    if(closedSet.Contains(neighbor))
                        continue;
                    
                    float heightCurrent  = CalculateHeight(map, mapSize, currentPos.x, currentPos.y);
                    float heightNeighbor = CalculateHeight(map, mapSize, neighbor.x, neighbor.y);
                    float flatDist = Vector2.Distance(currentPos, neighbor);
                    float heightDiff = Mathf.Abs(heightNeighbor - heightCurrent) * terrainSize.y;// scale to world units
                    float slope = flatDist > 0 ? heightDiff / flatDist : 0;
                    if (slope > maxSlope)
                    continue;
                    float slopeCost = flatDist * (powerSlope + slope * slope * slopeAvoidance);
                    float moveCost = GetCost(currentPos) + slopeCost;

                    if (moveCost < GetCost(neighbor))
                    {
                        costFromOrigin[neighbor] = moveCost;
                        parent[neighbor]         = currentPos;

                         float priority =
                            moveCost +
                            Vector2.Distance(neighbor, destination);

                        openSet.Enqueue(neighbor, priority);
                    }
                }          
            }
            if (!found)
            Debug.LogWarning($"No path found for iteration {iteration}");
        }
    
    }
    float GetCost(Vector2 pos)
    {
        return costFromOrigin.ContainsKey(pos) ? costFromOrigin[pos] : float.MaxValue / 2f;
    }
    

    float CalculateHeight(float[] nodes, int mapSize, float posX, float posY) 
    {
        int coordX = Mathf.Clamp((int)posX, 0, mapSize - 2);
        int coordY = Mathf.Clamp((int)posY, 0, mapSize - 2);
        float height;
        float x = posX - coordX;
        float y = posY - coordY;

        int nodeIndexNW = coordY * mapSize + coordX;
        float heightNW = nodes[nodeIndexNW];
        float heightNE = nodes[nodeIndexNW + 1];
        float heightSW = nodes[nodeIndexNW + mapSize];
        float heightSE = nodes[nodeIndexNW + mapSize + 1];


        return height = heightNW * (1 - x) * (1 - y) + heightNE * x * (1 - y) + heightSW * (1 - x) * y + heightSE * x * y;

        
    }

    List<Vector2> GetNeighbors(Vector2 pos, int mapSize)
    {
        List<Vector2> neighbors = new List<Vector2>();

    int[,] directions = new int[,]
    {
        // Cardinal
        {pDist,0},{-pDist,0},{0,pDist},{0,-pDist},
        // Diagonal 
        {pDist,pDist},{pDist,-pDist},{-pDist,pDist},{-pDist,-pDist},
        // Knight-move 
        {pDist,1},{pDist,-1},{-pDist,1},{-pDist,-pDist},
        {1,pDist},{1,-pDist},{-1,pDist},{-1,-pDist}
    };

        for (int i = 0; i < directions.GetLength(0); i++)
        {
            int nx = Mathf.RoundToInt(pos.x) + directions[i, 0];
            int ny = Mathf.RoundToInt(pos.y) + directions[i, 1];

            if (nx < 0 || nx >= mapSize || ny < 0 || ny >= mapSize) continue;

            neighbors.Add(new Vector2(nx, ny));
        }

        return neighbors;
    }

    List<Vector2> RetracePath(Vector2 start, Vector2 end)
    {
        List<Vector2> path = new List<Vector2>();
        Vector2 current = end;

        while (current != start)
        {
            path.Add(current);
            current = parent[current];
        }
        path.Add(start);
        path.Reverse();
        return path;
    }

    void CreateSplineFromPath(List<Vector2> path, float[] map, int mapSize)
    {
        Spline spline = splineContainer.AddSpline();
        foreach (Vector2 point in path)
        {
            // Convert heightmap coords back to world position
            float worldX = terrainWorldPos.x + (point.x / mapSize) * terrainSize.x;
            float worldZ = terrainWorldPos.z + (point.y / mapSize) * terrainSize.z;
            float worldY = terrainWorldPos.y + CalculateHeight(map, mapSize, point.x, point.y) * terrainSize.y;
            spline.Add(new BezierKnot(new Unity.Mathematics.float3(worldX, worldY, worldZ)),TangentMode.AutoSmooth);
        }
    }

    public void resetSplineContainer(SplineContainer splineContainer)
    {
        foreach (var spline in splineContainer.Splines)
        {
            splineContainer.RemoveSpline(spline);
        }
    }
    public void DeformTerrainAlongSplines()
    {

        if (splineContainer == null || splineContainer.Splines.Count == 0)
        {
            Debug.LogWarning("No splines to deform along.");
            return;
        }

        TerrainData td     = _terrain.terrainData;
        int resolution     = td.heightmapResolution;
        Vector3 tPos       = _terrain.transform.position;
        Vector3 tSize      = td.size;

        float[,] heights   = td.GetHeights(0, 0, resolution, resolution);
        float[,] targetHeights = new float[resolution, resolution];
        float[,] weights       = new float[resolution, resolution];
        float halfWidth    = roadWidth * 0.5f;
        float falloff      = roadWidth * falloffMultiplier;

        foreach (Spline spline in splineContainer.Splines)
        {
            if (spline.Count < 2) continue;

            float splineLength = spline.GetLength();
            // Two samples per world unit gives smooth coverage
            int samples = Mathf.Max(2, Mathf.CeilToInt(splineLength * 2f));

            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;


                float3 wp3      = spline.EvaluatePosition(t);
                float3 tangent3 = spline.EvaluateTangent(t);
                Vector3 worldPos = new Vector3(wp3.x, wp3.y, wp3.z);
                Vector3 forward  = ((Vector3)new Vector3(tangent3.x, tangent3.y, tangent3.z)).normalized;
                Vector3 right    = Vector3.Cross(Vector3.up, forward).normalized;

                float targetHeight = (worldPos.y - tPos.y - terrainDepth) / tSize.y;

                for (int j = -crossSamples; j <= crossSamples; j++)
                {
                    float percent   = j / (float)crossSamples;
                    float offset    = percent * (halfWidth + falloff);
                    Vector3 offsetPos = worldPos + right * offset;

                    float normalizedX = (offsetPos.x - tPos.x) / tSize.x;
                    float normalizedZ = (offsetPos.z - tPos.z) / tSize.z;

                    int hx = Mathf.RoundToInt(normalizedX * (resolution - 1));
                    int hz = Mathf.RoundToInt(normalizedZ * (resolution - 1));

                    if (hx < 0 || hx >= resolution || hz < 0 || hz >= resolution)
                        continue;

                    float dist  = Mathf.Abs(offset);
                    float blend = 1f;
                    if (dist > halfWidth)
                    {
                        float edge = dist - halfWidth;
                        blend = 1f - Mathf.Clamp01(edge / falloff);
                    }
                    targetHeights[hz, hx] += targetHeight * blend;
                    weights[hz, hx]       += blend;
                }
            }
        }
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                if (weights[y, x] > 0)
                {
                    float avgTarget = targetHeights[y, x] / weights[y, x];
                    float totalBlend = Mathf.Clamp01(weights[y, x]);
                    heights[y, x] = Mathf.Lerp(heights[y, x], avgTarget, totalBlend);
                }
            }
        }
        td.SetHeights(0, 0, heights);
    }
}
