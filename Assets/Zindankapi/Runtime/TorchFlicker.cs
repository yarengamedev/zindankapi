using UnityEngine;

[RequireComponent(typeof(Light))]
public class TorchFlicker : MonoBehaviour
{
    [Range(0f, 0.6f)] public float amount = 0.22f;
    public float speed = 7f;
    public float wobble = 0.015f;

    Light lightSource;
    float baseIntensity;
    float seed;
    Vector3 basePosition;

    void OnEnable()
    {
        lightSource = GetComponent<Light>();
        baseIntensity = lightSource.intensity;
        seed = Random.value * 100f;
        basePosition = transform.localPosition;
    }

    void OnDisable()
    {
        if (lightSource != null) lightSource.intensity = baseIntensity;
        transform.localPosition = basePosition;
    }

    void Update()
    {
        float t = Time.time * speed + seed;
        float n = Mathf.PerlinNoise(t, seed) * 0.65f + Mathf.PerlinNoise(t * 2.9f, seed + 13f) * 0.35f;
        lightSource.intensity = baseIntensity * (1f - amount + 2f * amount * n);
        float s = t * 0.6f;
        transform.localPosition = basePosition + new Vector3(Mathf.PerlinNoise(s, 1.7f) - 0.5f, Mathf.PerlinNoise(s, 5.3f) - 0.5f,
                                                             Mathf.PerlinNoise(s, 9.1f) - 0.5f) * (2f * wobble);
    }
}
