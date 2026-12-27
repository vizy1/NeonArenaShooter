using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelLibrary
{
    private static readonly Dictionary<string, Material> EnemyMaterialCache = new Dictionary<string, Material>();

    public static GameObject Spawn(string resourcePath, Transform parent, Vector3 localPosition,
        Quaternion localRotation, Vector3 localScale)
    {
        GameObject prefab = Resources.Load<GameObject>(resourcePath);
        if (prefab == null)
            return null;

        GameObject instance = Object.Instantiate(prefab, parent, false);
        instance.name = prefab.name;
        instance.transform.localPosition = localPosition;
        instance.transform.localRotation = localRotation;
        instance.transform.localScale = localScale;

        Collider[] colliders = instance.GetComponentsInChildren<Collider>(true);
        for (int i = 0; i < colliders.Length; i++)
            Object.Destroy(colliders[i]);

        if (resourcePath.EndsWith("BasicSoldier", System.StringComparison.Ordinal))
            ApplyEnemyAlbedo(instance, "Textures/Enemies/BasicSoldier_Albedo");
        else if (resourcePath.EndsWith("JetpackSniper", System.StringComparison.Ordinal))
            ApplyEnemyAlbedo(instance, "Textures/Enemies/JetpackSniper_Albedo");

        return instance;
    }

    public static void ApplyEnemyAlbedo(GameObject root, string textureResourcePath)
    {
        if (root == null)
            return;

        Texture2D atlas = Resources.Load<Texture2D>(textureResourcePath);
        if (atlas == null)
        {
            Debug.LogError("Neon Arena: не найдена текстура врага Resources/" + textureResourcePath + ".png");
            return;
        }

        Material material = GetOrCreateEnemyMaterial(textureResourcePath, atlas);
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer renderer = renderers[i];
            if (renderer == null)
                continue;

            // Both supplied GLBs contain a single UV0 atlas and a single opaque material.
            // Assign the atlas directly instead of depending on importer-specific shader
            // property names or emissive/base-colour conversion.
            Material[] materials = renderer.sharedMaterials;
            if (materials == null || materials.Length == 0)
                materials = new Material[1];
            for (int m = 0; m < materials.Length; m++)
                materials[m] = material;
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.enabled = true;
        }
    }

    private static Material GetOrCreateEnemyMaterial(string key, Texture2D atlas)
    {
        Material cached;
        if (EnemyMaterialCache.TryGetValue(key, out cached) && cached != null)
            return cached;

        // The supplied atlas is a baked colour/detail map. Unlit/Texture avoids
        // importer material factors or scene lighting tinting the atlas into pastel
        // patches. The atlas itself carries the armour shading and highlights.
        Shader shader = Shader.Find("Unlit/Texture");
        if (shader == null)
            shader = Shader.Find("Standard");
        if (shader == null)
        {
            Debug.LogError("Neon Arena: не найден совместимый шейдер для текстуры врага.");
            return null;
        }

        Material material = new Material(shader);
        material.name = "Enemy Textured Opaque - " + atlas.name;
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", atlas);
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", atlas);
        if (material.HasProperty("_BaseColorTexture")) material.SetTexture("_BaseColorTexture", atlas);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_MainTex_ST")) material.SetVector("_MainTex_ST", new Vector4(1f, 1f, 0f, 0f));
        if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.05f);
        if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", 0.24f);
        if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.24f);
        if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
        if (material.HasProperty("_AlphaClip")) material.SetFloat("_AlphaClip", 0f);
        if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
        material.SetOverrideTag("RenderType", "Opaque");
        material.renderQueue = (int)RenderQueue.Geometry;
        material.DisableKeyword("_ALPHATEST_ON");
        material.DisableKeyword("_ALPHABLEND_ON");
        material.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        if (material.HasProperty("_Mode")) material.SetFloat("_Mode", 0f);

        EnemyMaterialCache[key] = material;
        return material;
    }

    public static void Tint(GameObject root, Color color, float emission = 0.35f)
    {
        if (root == null) return;
        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        MaterialPropertyBlock block = new MaterialPropertyBlock();
        for (int i = 0; i < renderers.Length; i++)
        {
            renderers[i].GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            block.SetColor("_EmissionColor", color * emission);
            renderers[i].SetPropertyBlock(block);
        }
    }
}
