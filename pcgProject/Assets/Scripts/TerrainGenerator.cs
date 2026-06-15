using UnityEngine;
using UnityEngine.Splines.ExtrusionShapes;

public class TerrainGenerator : MonoBehaviour
{
    public int seed;
    private Terrain terrain;
    private HeightMapGenerator heightMapGenerator;
    private Erosion erosion;
    private Pathfinding pathfinding;
    private RoadMask roadmask;
    public int mapSize = 512;
    public float heightMultiplier = 50f;
    public int numRoads;
    float[] map;
    void Start()
    {
        
    }
    [ContextMenu("Generate Terrain")]
    public void GenerateTerrain()
    {
        terrain = GetComponent<Terrain>();
        heightMapGenerator = GetComponent<HeightMapGenerator>();

        map = heightMapGenerator.Generate(mapSize, seed);
        CreateTerrain();


    }
    [ContextMenu("CreateRoads")]
    public void createRoads()
    {
        erosion = GetComponent<Erosion>();
        terrain = GetComponent<Terrain>();
        map = GetComponent<HeightMapGenerator>().Generate (mapSize, seed);
        CreateTerrain();
        pathfinding = GetComponent<Pathfinding>();
        pathfinding.FindPath(map,mapSize,terrain,numRoads,true);
        //pathfinding.DeformTerrainAlongSplines();
        roadmask = GetComponent<RoadMask>();
        roadmask.BakeRoadMask();
    }

    public void CreateTerrain()
    {
        float[,] heights = new float[mapSize, mapSize];

        for (int y = 0; y < mapSize; y++)
        {
            for (int x = 0; x < mapSize; x++)
            {
                heights[y, x] = map[y * mapSize + x];
            }
        }

        TerrainData terrainData = terrain.terrainData;


        terrainData.heightmapResolution = mapSize + 1;


        terrainData.size = new Vector3(mapSize, heightMultiplier, mapSize);


        terrainData.SetHeights(0, 0, heights);
   
    }
}
