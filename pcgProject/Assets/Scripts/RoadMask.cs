using UnityEngine;
using UnityEngine.Splines;

public class RoadMask : MonoBehaviour
{
    [Header("References")]
    public Terrain terrain;
    public Material terrainMaterial;

    [Header("Mask Settings")]
    public int maskResolution = 4096;
    public float roadWidth = 4f;
    public float falloffMultiplier = 0.5f;
    private int samplesPerSpline = 3000;
    public Texture2D roadTexture;
    public SplineContainer splineContainer;
    private Texture2D _roadMask;
[ContextMenu("Bake Road Mask")]
    public void BakeRoadMask()
    {
        
        if (terrain == null || terrainMaterial == null) return;

        TerrainData td   = terrain.terrainData;
        Vector3 tPos     = terrain.transform.position;
        Vector3 tSize    = td.size;

        terrainMaterial.SetVector("_TerrainWorldPos", new Vector4(tPos.x, tPos.y, tPos.z, 0));
        terrainMaterial.SetVector("_TerrainSize",     new Vector4(tSize.x, tSize.y, tSize.z, 0));

        _roadMask = new Texture2D(maskResolution, maskResolution, TextureFormat.RFloat, false);
        Color[] pixels = new Color[maskResolution * maskResolution];

        float halfWidth = roadWidth * 0.5f;
        float falloff   = roadWidth * falloffMultiplier;

        foreach (Spline spline in splineContainer.Splines)
        {
            if (spline.Count < 2) continue;

            for (int i = 0; i <= samplesPerSpline; i++)
            {
                float t = i / (float)samplesPerSpline;

                var     wp3     = spline.EvaluatePosition(t);
                var     tan3    = spline.EvaluateTangent(t);
                Vector3 worldPos = new Vector3(wp3.x, wp3.y, wp3.z);
                Vector3 forward  = new Vector3(tan3.x, tan3.y, tan3.z).normalized;
                Vector3 right    = Vector3.Cross(Vector3.up, forward).normalized;

                int crossSamples = 20;
                for (int j = -crossSamples; j <= crossSamples; j++)
                {
                    float percent    = j / (float)crossSamples;
                    float offset     = percent * (halfWidth + falloff);
                    Vector3 offsetPos = worldPos + right * offset;

                    // World XZ → [0,1] UV → pixel index, matching the shader's roadUV
                    float u = (offsetPos.x - tPos.x) / tSize.x;
                    float v = (offsetPos.z - tPos.z) / tSize.z;

                    int px = Mathf.RoundToInt(u * (maskResolution - 1));
                    int py = Mathf.RoundToInt(v * (maskResolution - 1));

                    if (px < 0 || px >= maskResolution || py < 0 || py >= maskResolution) continue;

                    float dist  = Mathf.Abs(offset);
                    float blend = dist <= halfWidth
                        ? 1f
                        : 1f - Mathf.Clamp01((dist - halfWidth) / falloff);

                    int idx = py * maskResolution + px;

                    pixels[idx].r = Mathf.Max(pixels[idx].r, blend);
                }
            }
        }

        _roadMask.SetPixels(pixels);
        _roadMask.Apply();
        terrainMaterial.SetTexture("_RoadTexture", roadTexture);
        terrainMaterial.SetTexture("_RoadMask", _roadMask);
        Debug.Log("Road mask baked.");
    }

}
