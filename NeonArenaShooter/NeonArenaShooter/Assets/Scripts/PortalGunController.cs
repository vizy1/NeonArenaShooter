using System.Collections.Generic;
using UnityEngine;

// A compact Portal-style device: both endpoints are placed on marked vertical surfaces.
// The portal cameras render the linked view (without recursively drawing portal surfaces),
// while player and Rigidbody crossing is handled in LateUpdate.
public class PortalGunController : MonoBehaviour
{
    private const float PortalWidth = 1.28f;
    private const float PortalHeight = 2.15f;
    private const float CrossingOffset = 0.72f;
    // Layer 10 is reserved for the arena floor (Ground). Portal surfaces use an
    // independent layer so portal cameras still render the floor on the far side.
    private const int PortalLayer = 11;

    private Camera playerCamera;
    private PlayerController player;
    private readonly Transform[] portals = new Transform[2];
    private readonly Camera[] portalCameras = new Camera[2];
    private readonly RenderTexture[] portalTextures = new RenderTexture[2];
    private readonly Material[] portalSurfaceMaterials = new Material[2];
    private readonly float[] previousSide = new float[2];
    private readonly Dictionary<Rigidbody, float> rigidbodyCooldowns = new Dictionary<Rigidbody, float>();
    private readonly Dictionary<Rigidbody, float[]> rigidbodyPreviousSides = new Dictionary<Rigidbody, float[]>();
    private Material blueMaterial;
    private Material orangeMaterial;
    private static Texture2D sharedPortalParticleTexture;

    public void Initialize(Camera camera, PlayerController owner)
    {
        playerCamera = camera;
        player = owner;
        blueMaterial = MakePortalMaterial(new Color(0.05f, 0.55f, 1f));
        orangeMaterial = MakePortalMaterial(new Color(1f, 0.34f, 0.055f));
    }

    public void PlacePortal(int index)
    {
        if (playerCamera == null || index < 0 || index > 1) return;

        Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
        RaycastHit hit;
        if (!Physics.Raycast(ray, out hit, 85f, ~(1 << 8))) return;

        PortalableSurface surface = hit.collider.GetComponent<PortalableSurface>();
        if (surface == null) surface = hit.collider.GetComponentInParent<PortalableSurface>();
        if (surface == null || !surface.CanPlacePortal) return;

        // This prototype supports vertical portal surfaces, not floors or ceilings.
        if (Mathf.Abs(Vector3.Dot(hit.normal.normalized, Vector3.up)) > 0.78f) return;

        Vector3 up = Vector3.up;
        Quaternion rotation = Quaternion.LookRotation(hit.normal.normalized, up);
        Vector3 position = hit.point + hit.normal.normalized * 0.045f;

        RemovePortal(index);
        portals[index] = CreatePortal(index, position, rotation);
        previousSide[index] = PlayerPortalPoint(portals[index]).z;
    }

    private Transform CreatePortal(int index, Vector3 position, Quaternion rotation)
    {
        GameObject root = new GameObject(index == 0 ? "Blue Portal" : "Orange Portal");
        root.transform.SetPositionAndRotation(position, rotation);
        root.layer = PortalLayer;

        RenderTexture texture = new RenderTexture(512, 860, 24, RenderTextureFormat.ARGB32);
        texture.name = index == 0 ? "Blue Portal View" : "Orange Portal View";
        texture.antiAliasing = 1;
        texture.filterMode = FilterMode.Bilinear;
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.useMipMap = false;
        texture.autoGenerateMips = false;
        texture.Create();
        portalTextures[index] = texture;

        Shader surfaceShader = Shader.Find("Unlit/Texture");
        if (surfaceShader == null) surfaceShader = Shader.Find("Sprites/Default");
        Material surfaceMaterial = new Material(surfaceShader);
        surfaceMaterial.name = index == 0 ? "Blue Portal Surface" : "Orange Portal Surface";
        if (surfaceMaterial.HasProperty("_MainTex")) surfaceMaterial.SetTexture("_MainTex", texture);
        if (surfaceMaterial.HasProperty("_BaseMap")) surfaceMaterial.SetTexture("_BaseMap", texture);
        surfaceMaterial.mainTexture = texture;
        if (surfaceMaterial.HasProperty("_Color")) surfaceMaterial.SetColor("_Color", Color.white);
        if (surfaceMaterial.HasProperty("_BaseColor")) surfaceMaterial.SetColor("_BaseColor", Color.white);
        portalSurfaceMaterials[index] = surfaceMaterial;

        GameObject aperture = GameObject.CreatePrimitive(PrimitiveType.Quad);
        aperture.name = "Portal View Surface";
        aperture.transform.SetParent(root.transform, false);
        aperture.transform.localPosition = new Vector3(0f, 0f, 0.012f);
        aperture.transform.localScale = new Vector3(PortalWidth, PortalHeight, 1f);
        aperture.layer = PortalLayer;
        aperture.GetComponent<Renderer>().sharedMaterial = surfaceMaterial;
        Collider apertureCollider = aperture.GetComponent<Collider>();
        if (apertureCollider != null) Destroy(apertureCollider);

        GameObject rim = new GameObject("Energy Rim");
        rim.transform.SetParent(root.transform, false);
        rim.layer = PortalLayer;
        MeshFilter filter = rim.AddComponent<MeshFilter>();
        MeshRenderer rimRenderer = rim.AddComponent<MeshRenderer>();
        filter.sharedMesh = CreateEllipticRingMesh(PortalWidth * 0.5f, PortalHeight * 0.5f, 0.055f, 48);
        rimRenderer.sharedMaterial = index == 0 ? blueMaterial : orangeMaterial;

        GameObject glow = new GameObject("Portal Glow");
        glow.transform.SetParent(root.transform, false);
        glow.transform.localPosition = new Vector3(0f, 0f, 0.08f);
        glow.layer = PortalLayer;
        Light light = glow.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = index == 0 ? new Color(0.05f, 0.45f, 1f) : new Color(1f, 0.22f, 0.035f);
        light.intensity = 2.4f;
        light.range = 5f;

        ParticleSystem particles = root.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = particles.main;
        main.playOnAwake = false;
        main.loop = true;
        main.startLifetime = 1.15f;
        main.startSpeed = 0.12f;
        main.startSize = 0.07f;
        main.startColor = index == 0 ? new Color(0.25f, 0.75f, 1f, 0.9f) : new Color(1f, 0.54f, 0.22f, 0.9f);
        main.maxParticles = 40;
        var emission = particles.emission;
        emission.rateOverTime = 18f;
        var shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = 0.62f;
        shape.radiusThickness = 0f;
        var particleRenderer = particles.GetComponent<ParticleSystemRenderer>();
        particleRenderer.renderMode = ParticleSystemRenderMode.Billboard;
        Shader portalParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (portalParticleShader == null) portalParticleShader = Shader.Find("Particles/Standard Unlit");
        if (portalParticleShader == null) portalParticleShader = Shader.Find("Sprites/Default");
        if (portalParticleShader != null)
        {
            Material portalParticleMaterial = new Material(portalParticleShader);
            portalParticleMaterial.name = index == 0 ? "Blue Portal Particle Material" : "Orange Portal Particle Material";
            Color particleColor = index == 0 ? new Color(0.25f, 0.75f, 1f, 0.9f) : new Color(1f, 0.54f, 0.22f, 0.9f);
            if (portalParticleMaterial.HasProperty("_Color")) portalParticleMaterial.SetColor("_Color", particleColor);
            if (portalParticleMaterial.HasProperty("_BaseColor")) portalParticleMaterial.SetColor("_BaseColor", particleColor);
            Texture2D softParticle = GetSoftPortalParticleTexture();
            if (portalParticleMaterial.HasProperty("_MainTex")) portalParticleMaterial.SetTexture("_MainTex", softParticle);
            if (portalParticleMaterial.HasProperty("_BaseMap")) portalParticleMaterial.SetTexture("_BaseMap", softParticle);
            particleRenderer.sharedMaterial = portalParticleMaterial;
        }
        else
        {
            // Avoid Unity's magenta error material when no compatible particle shader exists.
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            emission.enabled = false;
            particleRenderer.enabled = false;
            Debug.LogWarning("Neon Arena: не найден шейдер портальных частиц; декоративные частицы отключены.");
        }
        particles.Play();

        GameObject cameraObject = new GameObject(index == 0 ? "Blue Portal Camera" : "Orange Portal Camera");
        cameraObject.transform.SetParent(root.transform, false);
        Camera viewCamera = cameraObject.AddComponent<Camera>();
        viewCamera.enabled = false;
        viewCamera.targetTexture = texture;
        viewCamera.cullingMask = ~(1 << 8 | 1 << PortalLayer);
        viewCamera.nearClipPlane = 0.03f;
        viewCamera.allowHDR = false;
        viewCamera.allowMSAA = true;
        viewCamera.useOcclusionCulling = false;
        portalCameras[index] = viewCamera;

        return root.transform;
    }

    private static Mesh CreateEllipticRingMesh(float rx, float ry, float thickness, int segments)
    {
        Mesh mesh = new Mesh();
        Vector3[] vertices = new Vector3[segments * 4];
        int[] triangles = new int[segments * 12];
        for (int i = 0; i < segments; i++)
        {
            float angle0 = i * Mathf.PI * 2f / segments;
            float angle1 = (i + 1) * Mathf.PI * 2f / segments;
            Vector2 outer0 = new Vector2(Mathf.Cos(angle0) * rx, Mathf.Sin(angle0) * ry);
            Vector2 outer1 = new Vector2(Mathf.Cos(angle1) * rx, Mathf.Sin(angle1) * ry);
            Vector2 inner0 = new Vector2(Mathf.Cos(angle0) * (rx - thickness), Mathf.Sin(angle0) * (ry - thickness));
            Vector2 inner1 = new Vector2(Mathf.Cos(angle1) * (rx - thickness), Mathf.Sin(angle1) * (ry - thickness));
            int vertex = i * 4;
            vertices[vertex] = outer0; vertices[vertex + 1] = outer1;
            vertices[vertex + 2] = inner0; vertices[vertex + 3] = inner1;
            int triangle = i * 12;
            triangles[triangle] = vertex; triangles[triangle + 1] = vertex + 1; triangles[triangle + 2] = vertex + 2;
            triangles[triangle + 3] = vertex + 1; triangles[triangle + 4] = vertex + 3; triangles[triangle + 5] = vertex + 2;
            triangles[triangle + 6] = vertex + 2; triangles[triangle + 7] = vertex + 1; triangles[triangle + 8] = vertex;
            triangles[triangle + 9] = vertex + 2; triangles[triangle + 10] = vertex + 3; triangles[triangle + 11] = vertex + 1;
        }
        mesh.vertices = vertices;
        mesh.triangles = triangles;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Texture2D GetSoftPortalParticleTexture()
    {
        if (sharedPortalParticleTexture != null)
            return sharedPortalParticleTexture;

        const int resolution = 32;
        Texture2D texture = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false);
        texture.name = "Neon Arena Soft Portal Particle";
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < resolution; y++)
        {
            for (int x = 0; x < resolution; x++)
            {
                float nx = (x + 0.5f) / resolution * 2f - 1f;
                float ny = (y + 0.5f) / resolution * 2f - 1f;
                float distance = Mathf.Sqrt(nx * nx + ny * ny);
                float alpha = Mathf.Clamp01((1f - distance) * 5f);
                alpha = alpha * alpha * (3f - 2f * alpha);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }
        texture.Apply(false, true);
        sharedPortalParticleTexture = texture;
        return sharedPortalParticleTexture;
    }

    private static Material MakePortalMaterial(Color color)
    {
        Shader shader = Shader.Find("Standard");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        if (shader == null) return null;
        Material material = new Material(shader);
        material.color = color;
        if (material.HasProperty("_EmissionColor"))
        {
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", color * 3.2f);
        }
        return material;
    }

    private Vector3 PlayerPortalPoint(Transform portal)
    {
        Vector3 center = player.transform.position + Vector3.up * 0.9f;
        return portal.InverseTransformPoint(center);
    }

    private void LateUpdate()
    {
        if (player == null || player.IsDead || portals[0] == null || portals[1] == null) return;

        UpdatePortalViews();
        ProcessRigidbodyPortals();

        for (int i = 0; i < 2; i++)
        {
            Transform source = portals[i];
            Transform destination = portals[1 - i];
            Vector3 local = PlayerPortalPoint(source);
            bool crossed = previousSide[i] > 0.48f && local.z <= 0.48f;
            previousSide[i] = local.z;
            if (!crossed) continue;
            if (Mathf.Abs(local.x) > PortalWidth * 0.5f - 0.06f || local.y < -0.75f || local.y > PortalHeight * 0.55f) continue;

            Vector3 exitLocal = new Vector3(-local.x, local.y, CrossingOffset);
            Vector3 destinationPosition = destination.TransformPoint(exitLocal) - Vector3.up * 0.9f;
            Quaternion rotate = destination.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(source.rotation);
            Quaternion destinationRotation = rotate * player.transform.rotation;
            player.TeleportThroughPortal(destinationPosition, destinationRotation);
            previousSide[0] = PlayerPortalPoint(portals[0]).z;
            previousSide[1] = PlayerPortalPoint(portals[1]).z;
            break;
        }
    }

    private void UpdatePortalViews()
    {
        Quaternion halfTurn = Quaternion.Euler(0f, 180f, 0f);
        for (int i = 0; i < 2; i++)
        {
            Transform source = portals[i];
            Transform destination = portals[1 - i];
            Camera view = portalCameras[i];
            if (source == null || destination == null || view == null || playerCamera == null) continue;

            Vector3 localPosition = source.InverseTransformPoint(playerCamera.transform.position);
            Vector3 mappedPosition = new Vector3(-localPosition.x, localPosition.y, -localPosition.z);
            Quaternion mapping = destination.rotation * halfTurn * Quaternion.Inverse(source.rotation);
            view.transform.SetPositionAndRotation(destination.TransformPoint(mappedPosition), mapping * playerCamera.transform.rotation);
            view.fieldOfView = playerCamera.fieldOfView;
            // The target is a tall portal aperture, not a 16:9 monitor. Using the
            // main-camera projection stretches/crops the remote view inside the portal.
            view.aspect = PortalWidth / PortalHeight;
            view.farClipPlane = playerCamera.farClipPlane;
            view.clearFlags = CameraClearFlags.SolidColor;
            view.backgroundColor = new Color(0.025f, 0.035f, 0.055f, 1f);
            view.ResetProjectionMatrix();

            // Oblique clipping hides the wall behind the exit aperture while retaining the world in front of it.
            Vector3 clipPoint = destination.position + destination.forward * 0.025f;
            Vector3 cameraPoint = view.worldToCameraMatrix.MultiplyPoint(clipPoint);
            Vector3 cameraNormal = view.worldToCameraMatrix.MultiplyVector(destination.forward).normalized;
            Vector4 clipPlane = new Vector4(cameraNormal.x, cameraNormal.y, cameraNormal.z,
                -Vector3.Dot(cameraPoint, cameraNormal));
            view.projectionMatrix = view.CalculateObliqueMatrix(clipPlane);
            view.Render();
            // Restore the regular projection so the next frame starts from the
            // correct portal aspect/FOV rather than accumulating oblique matrices.
            view.ResetProjectionMatrix();
        }
    }

    private void ProcessRigidbodyPortals()
    {
        for (int portalIndex = 0; portalIndex < 2; portalIndex++)
        {
            Transform source = portals[portalIndex];
            Transform destination = portals[1 - portalIndex];
            Collider[] overlaps = Physics.OverlapBox(source.position + source.forward * 0.42f,
                new Vector3(PortalWidth * 0.44f, PortalHeight * 0.44f, 0.65f), source.rotation);

            for (int i = 0; i < overlaps.Length; i++)
            {
                Rigidbody body = overlaps[i].attachedRigidbody;
                if (body == null || body.isKinematic || body.transform.IsChildOf(player.transform)) continue;
                float cooldown;
                if (rigidbodyCooldowns.TryGetValue(body, out cooldown) && Time.time < cooldown) continue;

                float[] sides;
                if (!rigidbodyPreviousSides.TryGetValue(body, out sides))
                {
                    sides = new float[2];
                    sides[portalIndex] = source.InverseTransformPoint(body.position).z;
                    rigidbodyPreviousSides[body] = sides;
                    continue;
                }

                Vector3 local = source.InverseTransformPoint(body.position);
                bool crossed = sides[portalIndex] > 0.48f && local.z <= 0.48f;
                sides[portalIndex] = local.z;
                if (!crossed || Mathf.Abs(local.x) > PortalWidth * 0.5f || local.y < -0.85f || local.y > PortalHeight * 0.55f)
                    continue;

                Quaternion rotate = destination.rotation * Quaternion.Euler(0f, 180f, 0f) * Quaternion.Inverse(source.rotation);
                body.position = destination.TransformPoint(new Vector3(-local.x, local.y, CrossingOffset));
                body.rotation = rotate * body.rotation;
                body.linearVelocity = rotate * body.linearVelocity;
                body.angularVelocity = rotate * body.angularVelocity;
                rigidbodyCooldowns[body] = Time.time + 0.35f;
                sides[1 - portalIndex] = destination.InverseTransformPoint(body.position).z;
                sides[portalIndex] = 1000f;
            }
        }

        List<Rigidbody> stale = null;
        foreach (KeyValuePair<Rigidbody, float> pair in rigidbodyCooldowns)
        {
            if (pair.Key == null)
            {
                if (stale == null) stale = new List<Rigidbody>();
                stale.Add(pair.Key);
            }
        }
        if (stale != null)
        {
            for (int i = 0; i < stale.Count; i++)
            {
                rigidbodyCooldowns.Remove(stale[i]);
                rigidbodyPreviousSides.Remove(stale[i]);
            }
        }
    }

    private void RemovePortal(int index)
    {
        if (portals[index] != null) Destroy(portals[index].gameObject);
        portals[index] = null;
        portalCameras[index] = null;
        if (portalTextures[index] != null)
        {
            portalTextures[index].Release();
            Destroy(portalTextures[index]);
            portalTextures[index] = null;
        }
        if (portalSurfaceMaterials[index] != null)
        {
            Destroy(portalSurfaceMaterials[index]);
            portalSurfaceMaterials[index] = null;
        }
        previousSide[index] = 0f;
    }

    public void ClearPortals()
    {
        RemovePortal(0);
        RemovePortal(1);
        rigidbodyCooldowns.Clear();
        rigidbodyPreviousSides.Clear();
    }

    private void OnDestroy()
    {
        ClearPortals();
        if (blueMaterial != null) Destroy(blueMaterial);
        if (orangeMaterial != null) Destroy(orangeMaterial);
    }
}
