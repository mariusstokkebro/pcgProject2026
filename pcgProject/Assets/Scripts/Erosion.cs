using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;
using UnityEngine.Splines.ExtrusionShapes;
public class Erosion : MonoBehaviour {

    public int seed;
    [Range (2, 8)]
    public int erosionRadius = 3;
    [Range (0, 1)]
    public float inertia = .05f; // At zero, water will instantly change direction to flow downhill. At 1, water will never change direction. 

    [Range (0, 1)]
    public float erodeSpeed = .3f;
    [Range (0, 1)]
    public float depositSpeed = .3f;
    [Range (0, 1)]
    public float evaporateSpeed = .01f;
    public float gravity = 4;
    public int maxDropletLifetime = 30;
    public float initialWaterVolume = 1;
    public float initialSpeed = 1;
    public bool splineEnabled = true;


    // Indices and weights of erosion brush precomputed for every node
    int[][] erosionBrushIndices;
    float[][] erosionBrushWeights;
    System.Random prng;
    public SplineContainer splineContainer;
    int currentSeed;
    int currentErosionRadius;
    int currentMapSize;
    private Spline spline;
    private Vector3 terrainWorldPos;
    private Vector3 terrainSize;

    private Terrain _terrain;
    // Initialization creates a System.Random object and precomputes indices and weights of erosion brush
    void Initialize (int mapSize, bool resetSeed) {
        if (resetSeed || prng == null || currentSeed != seed) {
            prng = new System.Random (seed);
            currentSeed = seed;
        }

        if (erosionBrushIndices == null || currentErosionRadius != erosionRadius || currentMapSize != mapSize) {
            InitializeBrushIndices (mapSize, erosionRadius);
            currentErosionRadius = erosionRadius;
            currentMapSize = mapSize;
        }
        resetSplineContainer(splineContainer);
    }

    public void Erode (float[] map, int mapSize, Terrain terrain, int numIterations = 1, bool resetSeed = false) {
        _terrain = terrain;
        terrainWorldPos = terrain.transform.position;
        terrainSize = terrain.terrainData.size;
        Initialize (mapSize, resetSeed);

        for (int iteration = 0; iteration < numIterations; iteration++) {
            // Create water droplet at random point on map
            float ogPosX = prng.Next (0, mapSize - 1);
            float ogPosY = prng.Next (0, mapSize - 1);
            float ogDirX = 0;
            float ogDirY = 0;
            float ogSpeed = initialSpeed;
            float ogWater = initialWaterVolume;
            for(int routeIteration = 0; routeIteration < 10; routeIteration++)
            {
                float posX = ogPosX;
                float posY = ogPosY;
                float dirX = ogDirX;
                float dirY = ogDirY;
                float speed = ogSpeed;
                float water = ogWater;
            
                for (int lifetime = 0; lifetime < maxDropletLifetime; lifetime++) {
                    if(lifetime == 0)
                    {
                        spline = new Spline();
                    }
                    int nodeX = (int) posX;
                    int nodeY = (int) posY;
                    int dropletIndex = nodeY * mapSize + nodeX;
                    // Calculate droplet's offset inside the cell (0,0) = at NW node, (1,1) = at SE node
                    float cellOffsetX = posX - nodeX;
                    float cellOffsetY = posY - nodeY;
                    // Calculate droplet's height and direction of flow with bilinear interpolation of surrounding heights
                    HeightAndGradient heightAndGradient = CalculateHeightAndGradient (map, mapSize, posX, posY);
                    ChangeTerrainAroundDroplet(heightAndGradient.height,map,dropletIndex);
                
                    // Calculate droplet's height and direction of flow with bilinear interpolation of surrounding heights
                    dirX = (dirX * inertia - heightAndGradient.gradientX * (1 - inertia));
                    dirY = (dirY * inertia - heightAndGradient.gradientY * (1 - inertia));
                    // Normalize direction
                    float len = Mathf.Sqrt (dirX * dirX + dirY * dirY);
                    if (len != 0) {
                        dirX /= len;
                        dirY /= len;
                    }
                    posX += dirX;
                    posY += dirY;
                
                    // Stop simulating droplet if it's not moving or has flowed over edge of map
                    if ((dirX == 0 && dirY == 0) || posX < 0 || posX >= mapSize - 1 || posY < 0 || posY >= mapSize - 1) 
                    {
                        splineContainer.AddSpline(spline);
                        break;
                    }
                    // Find the droplet's new height and calculate the deltaHeight
                    float newHeight = CalculateHeightAndGradient (map, mapSize, posX, posY).height;
                    float deltaHeight = newHeight - heightAndGradient.height;
                    //create actual position of water droplets for spline

                    // Update droplet's speed and water content
                    speed = Mathf.Sqrt (speed * speed + deltaHeight * gravity);
                    water *= (1 - evaporateSpeed);
                    float normX = posX / (mapSize - 1f);
                    float normZ = posY / (mapSize - 1f);
                    float worldX = (terrainWorldPos.x + normX) * terrainSize.x;
                    float worldZ = (terrainWorldPos.z + normZ) * terrainSize.z;
                    float worldY = terrainWorldPos.y + newHeight * terrainSize.y;

                    float3 position = new float3(worldX,worldY,worldZ);
                    spline.Add(position);
                    if(lifetime == maxDropletLifetime -1 && splineEnabled)
                    {
                        splineContainer.AddSpline(spline);
                    }
                }  
            }
        }
    }

    void ChangeTerrainAroundDroplet(float targetHeight, float[]map, int dropletIndex)
    {
        
        // For each node in the brush radius, push height toward targetHeight.
        // erodeSpeed  → how fast we cut high ground down
        // depositSpeed→ how fast we fill low ground up
        for (int brushPointIndex = 0; brushPointIndex < erosionBrushIndices[dropletIndex].Length; brushPointIndex++) {
            int nodeIndex = erosionBrushIndices[dropletIndex][brushPointIndex];
            float brushWeight = erosionBrushWeights[dropletIndex][brushPointIndex];
            float currentHeight = map[nodeIndex];
            float delta = currentHeight - targetHeight;

            if (delta > 0f) {
                // Ground is above target → cut it down
                float cut = delta * 3 * brushWeight;
                map[nodeIndex] -= cut;
            } 
        }
    }

    


    HeightAndGradient CalculateHeightAndGradient (float[] nodes, int mapSize, float posX, float posY) {
        int coordX = (int) posX;
        int coordY = (int) posY;

        // Calculate droplet's offset inside the cell (0,0) = at NW node, (1,1) = at SE node
        float x = posX - coordX;
        float y = posY - coordY;

        // Calculate heights of the four nodes of the droplet's cell
        int nodeIndexNW = coordY * mapSize + coordX;
        float heightNW = nodes[nodeIndexNW];
        float heightNE = nodes[nodeIndexNW + 1];
        float heightSW = nodes[nodeIndexNW + mapSize];
        float heightSE = nodes[nodeIndexNW + mapSize + 1];

        // Calculate droplet's direction of flow with bilinear interpolation of height difference along the edges
        float gradientX = (heightNE - heightNW) * (1 - y) + (heightSE - heightSW) * y;
        float gradientY = (heightSW - heightNW) * (1 - x) + (heightSE - heightNE) * x;

        // Calculate height with bilinear interpolation of the heights of the nodes of the cell
        float height = heightNW * (1 - x) * (1 - y) + heightNE * x * (1 - y) + heightSW * (1 - x) * y + heightSE * x * y;

        return new HeightAndGradient () { height = height, gradientX = gradientX, gradientY = gradientY };
    }

    void InitializeBrushIndices (int mapSize, int radius) {
        erosionBrushIndices = new int[mapSize * mapSize][];
        erosionBrushWeights = new float[mapSize * mapSize][];

        int[] xOffsets = new int[radius * radius * 4];
        int[] yOffsets = new int[radius * radius * 4];
        float[] weights = new float[radius * radius * 4];
        float weightSum = 0;
        int addIndex = 0;

        for (int i = 0; i < erosionBrushIndices.GetLength (0); i++) {
            int centreX = i % mapSize;
            int centreY = i / mapSize;

            if (centreY <= radius || centreY >= mapSize - radius || centreX <= radius + 1 || centreX >= mapSize - radius) {
                weightSum = 0;
                addIndex = 0;
                for (int y = -radius; y <= radius; y++) {
                    for (int x = -radius; x <= radius; x++) {
                        float sqrDst = x * x + y * y;
                        if (sqrDst < radius * radius) {
                            int coordX = centreX + x;
                            int coordY = centreY + y;

                            if (coordX >= 0 && coordX < mapSize && coordY >= 0 && coordY < mapSize) {
                                float weight = 1 - Mathf.Sqrt (sqrDst) / radius;
                                weightSum += weight;
                                weights[addIndex] = weight;
                                xOffsets[addIndex] = x;
                                yOffsets[addIndex] = y;
                                addIndex++;
                            }
                        }
                    }
                }
            }

            int numEntries = addIndex;
            erosionBrushIndices[i] = new int[numEntries];
            erosionBrushWeights[i] = new float[numEntries];

            for (int j = 0; j < numEntries; j++) {
                erosionBrushIndices[i][j] = (yOffsets[j] + centreY) * mapSize + xOffsets[j] + centreX;
                erosionBrushWeights[i][j] = weights[j] / weightSum;
            }
        }
    }

    struct HeightAndGradient {
        public float height;
        public float gradientX;
        public float gradientY;
    }

    public void resetSplineContainer(SplineContainer splineContainer)
    {
        foreach (var spline in splineContainer.Splines)
        {
            splineContainer.RemoveSpline(spline);
        }
    }
}