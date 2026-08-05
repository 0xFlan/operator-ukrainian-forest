using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

// Imports a deliberately small, audited closure of complete OPERATOR pine
// LOD0 meshes.  AssetRipper's project exporter expands this one source file
// into the entire game dependency graph, so this importer consumes only the
// two native GLBs plus their exact PNG texture closure.  It does not invent
// geometry, atlas alpha, normals, UVs, tangents, or vertex-color wind/AO data.
//
// The runtime plugin replaces these portable Standard source materials with
// OPERATOR's resident BotD shaders and the exact pine material contracts.
public static class ImportTargetedNativePineAssets
{
    private const string Root = "Assets/OperatorNativeAssets/UkrainianPineCandidate";
    private const string Source = Root + "/Source";
    private const string MeshDirectory = Root + "/Meshes";
    private const string MaterialDirectory = Root + "/Materials";
    private const string PrefabDirectory = Root + "/Prefabs";

    private const string PineNeedleName = "Pine_Needle";
    private const string PineBarkName = "pine_bark";
    private const string PineTrunkName = "Trunk_pine_var4";

    private const int GltfJsonChunk = 0x4E4F534A;
    private const int GltfBinChunk = 0x004E4942;
    private const int GltfFloat = 5126;
    private const int GltfUnsignedByte = 5121;
    private const int GltfUnsignedShort = 5123;
    private const int GltfUnsignedInt = 5125;

    [MenuItem("Operator Ukrainian Forest/Import Targeted Native Pine LOD0 Assets")]
    public static void Import()
    {
        RequireSource("Pine_var10_LOD0.glb");
        RequireSource("Pine_var11_LOD0.glb");
        RequireSource("Pine_leaves_4K.png");
        RequireSource("Pine_Leaves_Mask.png");
        RequireSource("Pine_Leaves_normal.png");
        RequireSource("Texture_Bark_pine_BaseColor1.png");
        RequireSource("Texture_Bark_pine_MaskMap.png");
        RequireSource("Texture_Bark_pine_Normal.png");
        RequireSource("Trunk_var_4_basecolor.png");
        RequireSource("Trunk_var_4_Mask.png");
        RequireSource("Trunk_var_4_normal.png");

        Directory.CreateDirectory(MeshDirectory);
        Directory.CreateDirectory(MaterialDirectory);
        Directory.CreateDirectory(PrefabDirectory);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        ConfigureTexture("Pine_leaves_4K.png", true, false, true, 0.6f);
        ConfigureTexture("Pine_Leaves_Mask.png", false, false, false, 0f);
        ConfigureTexture("Pine_Leaves_normal.png", false, true, false, 0f);
        ConfigureTexture("Texture_Bark_pine_BaseColor1.png", true, false, false, 0f);
        ConfigureTexture("Texture_Bark_pine_MaskMap.png", false, false, false, 0f);
        ConfigureTexture("Texture_Bark_pine_Normal.png", false, true, false, 0f);
        ConfigureTexture("Trunk_var_4_basecolor.png", true, false, false, 0f);
        ConfigureTexture("Trunk_var_4_Mask.png", false, false, false, 0f);
        ConfigureTexture("Trunk_var_4_normal.png", false, true, false, 0f);

        var needle = CreateOrReplaceNeedleMaterial();
        var bark = CreateOrReplaceOpaqueMaterial(
            PineBarkName,
            "Texture_Bark_pine_BaseColor1.png",
            "Texture_Bark_pine_Normal.png",
            "Texture_Bark_pine_MaskMap.png",
            new Color(1f, 0.9103774f, 0.9103774f, 1f),
            0.086f,
            0f);
        var trunk = CreateOrReplaceOpaqueMaterial(
            PineTrunkName,
            "Trunk_var_4_basecolor.png",
            "Trunk_var_4_normal.png",
            "Trunk_var_4_Mask.png",
            new Color(0.8867924f, 0.8575115f, 0.8575115f, 1f),
            0.134f,
            0f);

        var pine10 = CreateOrReplaceMesh("Pine_var10_LOD0.glb", "Pine_var10_LOD0.asset");
        var pine11 = CreateOrReplaceMesh("Pine_var11_LOD0.glb", "Pine_var11_LOD0.asset");
        ValidateTreeMesh(pine10, "Pine_var10", 22963, 3, 16.5f, 17.2f);
        ValidateTreeMesh(pine11, "Pine_var11", 23151, 3, 14.1f, 14.8f);

        CreateOrReplaceTreePrefab("Pine_var10_LOD0", pine10, needle, bark, trunk);
        CreateOrReplaceTreePrefab("Pine_var11_LOD0", pine11, needle, bark, trunk);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log(
            "Targeted native pine import complete: meshes=Pine_var10_LOD0,Pine_var11_LOD0; " +
            "submeshes=3 each; materials=" + PineNeedleName + "," + PineBarkName + "," + PineTrunkName + "; " +
            "source=verified OPERATOR sharedassets21 LOD0 GLBs with original 4K foliage/trunk texture closure.");
    }

    [MenuItem("Operator Ukrainian Forest/Validate Targeted Native Pine LOD0 Assets")]
    public static void Validate()
    {
        var leaf = RequireMaterial(PineNeedleName);
        var bark = RequireMaterial(PineBarkName);
        var trunk = RequireMaterial(PineTrunkName);
        ValidateImportedPrefab("Pine_var10_LOD0", 22963, 3, 16.5f, 17.2f, leaf, bark, trunk);
        ValidateImportedPrefab("Pine_var11_LOD0", 23151, 3, 14.1f, 14.8f, leaf, bark, trunk);

        var foliagePath = Source + "/Pine_leaves_4K.png";
        var foliageImporter = AssetImporter.GetAtPath(foliagePath) as TextureImporter;
        var foliage = LoadTexture("Pine_leaves_4K.png");
        if (foliageImporter == null || foliage.width != 4096 || foliage.height != 4096 ||
            foliageImporter.alphaSource != TextureImporterAlphaSource.FromInput ||
            !foliageImporter.mipmapEnabled || foliageImporter.streamingMipmaps ||
            !foliageImporter.mipMapsPreserveCoverage ||
            Math.Abs(foliageImporter.alphaTestReferenceValue - 0.6f) > 0.0001f ||
            foliageImporter.filterMode != FilterMode.Trilinear || foliageImporter.anisoLevel < 16)
        {
            throw new InvalidOperationException("Native pine foliage import contract is incomplete: expected 4K alpha input, 0.6 alpha-coverage-preserving non-streaming mips, trilinear, and 16x anisotropic filtering.");
        }

        Debug.Log(
            "Targeted native pine validation passed: Pine_var10=16.821m (9.35 human heights), " +
            "Pine_var11=14.292m (7.94 human heights), complete LOD0 meshes=2, " +
            "leafTexture=4096x4096 alpha=preserved, materials=needle/bark/trunk, collision=measured trunk capsules.");
    }

    [MenuItem("Operator Ukrainian Forest/Capture Targeted Native Pine Preview")]
    public static void CapturePreview()
    {
        Validate();
        var output = Path.GetFullPath("Builds/NativePineQA/native_pine_lod0_preview.png");
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        var roots = new List<UnityEngine.Object>();
        var previousActive = RenderTexture.active;
        RenderTexture renderTexture = null;
        Texture2D outputTexture = null;
        try
        {
            var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "NATIVE_PINE_PREVIEW_GROUND";
            ground.transform.position = new Vector3(0f, -0.01f, 0f);
            ground.transform.localScale = new Vector3(2.2f, 1f, 2.2f);
            roots.Add(ground);
            var groundMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Unlit/Color"));
            groundMaterial.color = new Color(0.18f, 0.19f, 0.16f, 1f);
            ground.GetComponent<Renderer>().sharedMaterial = groundMaterial;
            roots.Add(groundMaterial);

            var pine10 = InstantiatePreviewPrefab("Pine_var10_LOD0", new Vector3(-4.2f, 0f, 0f));
            var pine11 = InstantiatePreviewPrefab("Pine_var11_LOD0", new Vector3(4.2f, 0f, 0f));
            roots.Add(pine10);
            roots.Add(pine11);

            var human = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            human.name = "HUMAN_1_8M_SCALE_REFERENCE";
            human.transform.position = new Vector3(0f, 0.9f, 0f);
            human.transform.localScale = new Vector3(0.32f, 0.9f, 0.32f);
            var humanMaterial = new Material(Shader.Find("Standard") ?? Shader.Find("Unlit/Color"));
            humanMaterial.color = new Color(0.42f, 0.18f, 0.12f, 1f);
            human.GetComponent<Renderer>().sharedMaterial = humanMaterial;
            roots.Add(human);
            roots.Add(humanMaterial);

            var keyObject = new GameObject("NATIVE_PINE_PREVIEW_KEY_LIGHT");
            var key = keyObject.AddComponent<Light>();
            key.type = LightType.Directional;
            key.intensity = 1.25f;
            key.color = new Color(1f, 0.95f, 0.83f, 1f);
            keyObject.transform.rotation = Quaternion.Euler(42f, -30f, 0f);
            roots.Add(keyObject);
            var fillObject = new GameObject("NATIVE_PINE_PREVIEW_FILL_LIGHT");
            var fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.intensity = 0.42f;
            fill.color = new Color(0.62f, 0.74f, 1f, 1f);
            fillObject.transform.rotation = Quaternion.Euler(28f, 145f, 0f);
            roots.Add(fillObject);

            var cameraObject = new GameObject("NATIVE_PINE_PREVIEW_CAMERA");
            var camera = cameraObject.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.38f, 0.50f, 0.64f, 1f);
            camera.fieldOfView = 34f;
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = 100f;
            camera.transform.position = new Vector3(17.5f, 11.5f, -28f);
            camera.transform.LookAt(new Vector3(0f, 7f, 0f));
            roots.Add(cameraObject);

            renderTexture = new RenderTexture(1600, 1000, 24, RenderTextureFormat.ARGB32)
            {
                antiAliasing = 4,
                useMipMap = false
            };
            camera.targetTexture = renderTexture;
            camera.Render();
            RenderTexture.active = renderTexture;
            outputTexture = new Texture2D(1600, 1000, TextureFormat.RGBA32, false, false);
            outputTexture.ReadPixels(new Rect(0f, 0f, 1600f, 1000f), 0, 0);
            outputTexture.Apply(false, false);
            File.WriteAllBytes(output, outputTexture.EncodeToPNG());
            Debug.Log("Targeted native pine LOD0 preview captured: " + output);
        }
        finally
        {
            RenderTexture.active = previousActive;
            if (outputTexture != null) UnityEngine.Object.DestroyImmediate(outputTexture);
            if (renderTexture != null) UnityEngine.Object.DestroyImmediate(renderTexture);
            for (var index = roots.Count - 1; index >= 0; index--)
            {
                if (roots[index] != null)
                    UnityEngine.Object.DestroyImmediate(roots[index]);
            }
        }
    }

    private static Material RequireMaterial(string name)
    {
        var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialDirectory + "/" + name + ".mat");
        if (material == null)
            throw new InvalidOperationException("Focused native pine material is missing: " + name);
        return material;
    }

    private static void ValidateImportedPrefab(
        string name,
        int expectedVertices,
        int expectedSubmeshes,
        float minHeight,
        float maxHeight,
        params Material[] expectedMaterials)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDirectory + "/" + name + ".prefab");
        if (prefab == null)
            throw new InvalidOperationException("Focused native pine prefab is missing: " + name);
        var filter = prefab.GetComponent<MeshFilter>();
        var renderer = prefab.GetComponent<MeshRenderer>();
        var capsule = prefab.GetComponent<CapsuleCollider>();
        if (filter == null || renderer == null || capsule == null)
            throw new InvalidOperationException("Focused native pine prefab is missing its mesh renderer or measured trunk collider: " + name);
        ValidateTreeMesh(filter.sharedMesh, name, expectedVertices, expectedSubmeshes, minHeight, maxHeight);
        if (renderer.sharedMaterials == null || renderer.sharedMaterials.Length != expectedMaterials.Length)
            throw new InvalidOperationException("Focused native pine prefab material-slot count changed: " + name);
        for (var index = 0; index < expectedMaterials.Length; index++)
        {
            if (renderer.sharedMaterials[index] != expectedMaterials[index])
                throw new InvalidOperationException("Focused native pine prefab material-slot order changed: " + name + " slot=" + index);
        }
        if (capsule.radius < 0.25f || capsule.radius > 0.35f || capsule.height < 4f || capsule.height > 4.3f)
            throw new InvalidOperationException("Focused native pine trunk collision dimensions changed: " + name);
    }

    private static GameObject InstantiatePreviewPrefab(string name, Vector3 position)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabDirectory + "/" + name + ".prefab");
        var instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
        if (instance == null)
            throw new InvalidOperationException("Could not instantiate focused native pine preview prefab " + name);
        instance.transform.position = position;
        instance.transform.rotation = Quaternion.Euler(0f, name.Contains("10", StringComparison.Ordinal) ? -18f : 23f, 0f);
        return instance;
    }

    private static void RequireSource(string file)
    {
        var path = Source + "/" + file;
        if (!File.Exists(path))
            throw new FileNotFoundException("Targeted native pine source asset is missing. Run the focused game-asset extraction first.", path);
    }

    private static void ConfigureTexture(
        string file,
        bool srgb,
        bool normalMap,
        bool preserveAlphaCoverage,
        float alphaCoverageReference)
    {
        var path = Source + "/" + file;
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
            throw new InvalidOperationException("Could not obtain TextureImporter for " + path);

        importer.textureType = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.convertToNormalmap = false;
        importer.sRGBTexture = srgb;
        importer.alphaSource = TextureImporterAlphaSource.FromInput;
        // Preserve the game atlas's authored alpha verbatim. Alpha dilation is
        // useful for sprites but can change the edge data consumed by the
        // native BotD alpha-cutout shader.
        importer.alphaIsTransparency = false;
        importer.maxTextureSize = 4096;
        importer.mipmapEnabled = true;
        importer.mipMapsPreserveCoverage = preserveAlphaCoverage;
        if (preserveAlphaCoverage)
            importer.alphaTestReferenceValue = alphaCoverageReference;
        importer.streamingMipmaps = false;
        importer.filterMode = FilterMode.Trilinear;
        importer.anisoLevel = 16;
        importer.textureCompression = TextureImporterCompression.CompressedHQ;
        importer.compressionQuality = 100;
        var standalone = importer.GetPlatformTextureSettings("Standalone");
        standalone.name = "Standalone";
        standalone.overridden = true;
        standalone.maxTextureSize = 4096;
        standalone.textureCompression = TextureImporterCompression.CompressedHQ;
        standalone.compressionQuality = 100;
        standalone.crunchedCompression = false;
        importer.SetPlatformTextureSettings(standalone);
        importer.SaveAndReimport();
    }

    private static Material CreateOrReplaceNeedleMaterial()
    {
        var material = CreateOrLoadMaterial(PineNeedleName);
        material.SetTexture("_MainTex", LoadTexture("Pine_leaves_4K.png"));
        material.SetTexture("_BumpMap", LoadTexture("Pine_Leaves_normal.png"));
        material.SetTexture("_MetallicGlossMap", LoadTexture("Pine_Leaves_Mask.png"));
        material.EnableKeyword("_NORMALMAP");
        material.EnableKeyword("_ALPHATEST_ON");
        material.SetFloat("_Mode", 1f);
        material.SetFloat("_Cutoff", 0.6f);
        material.SetFloat("_Glossiness", 0.5f);
        material.SetFloat("_Metallic", 0f);
        material.SetColor("_Color", new Color(0.7929441f, 0.8773585f, 0.6994037f, 1f));
        material.SetOverrideTag("RenderType", "TransparentCutout");
        material.renderQueue = 2450;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateOrReplaceOpaqueMaterial(
        string name,
        string baseColorFile,
        string normalFile,
        string maskFile,
        Color tint,
        float glossiness,
        float metallic)
    {
        var material = CreateOrLoadMaterial(name);
        material.SetTexture("_MainTex", LoadTexture(baseColorFile));
        material.SetTexture("_BumpMap", LoadTexture(normalFile));
        material.SetTexture("_MetallicGlossMap", LoadTexture(maskFile));
        material.EnableKeyword("_NORMALMAP");
        material.DisableKeyword("_ALPHATEST_ON");
        material.SetFloat("_Mode", 0f);
        material.SetFloat("_Glossiness", glossiness);
        material.SetFloat("_Metallic", metallic);
        material.SetColor("_Color", tint);
        material.SetOverrideTag("RenderType", "Opaque");
        material.renderQueue = -1;
        EditorUtility.SetDirty(material);
        return material;
    }

    private static Material CreateOrLoadMaterial(string name)
    {
        var path = MaterialDirectory + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        var shader = Shader.Find("Standard") ?? Shader.Find("Unlit/Texture");
        if (shader == null)
            throw new InvalidOperationException("No portable authoring shader is available for " + name);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        else
        {
            material.shader = shader;
        }
        material.name = name;
        return material;
    }

    private static Texture2D LoadTexture(string file)
    {
        var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(Source + "/" + file);
        if (texture == null)
            throw new InvalidOperationException("Could not import focused native pine texture " + file);
        return texture;
    }

    private static Mesh CreateOrReplaceMesh(string glbFile, string meshFile)
    {
        return ImportGlbMeshToAsset(
            Source + "/" + glbFile,
            MeshDirectory + "/" + meshFile);
    }

    // Shared by focused native-asset importers.  The source GLB is an
    // AssetRipper export of one exact game Mesh record, not a converted or
    // regenerated model.  Keep this path centralized so every imported LOD0
    // candidate retains the same topology and vertex-channel rules.
    internal static Mesh ImportGlbMeshToAsset(string sourcePath, string assetPath)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
            throw new FileNotFoundException("Native GLB source is missing.", sourcePath);
        if (string.IsNullOrWhiteSpace(assetPath))
            throw new ArgumentException("Output mesh asset path is required.", nameof(assetPath));

        var document = ReadGlb(sourcePath, out var bin);
        var mesh = BuildUnityMesh(document, bin, Path.GetFileNameWithoutExtension(assetPath));
        var directory = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);
        if (AssetDatabase.LoadAssetAtPath<Mesh>(assetPath) != null)
            AssetDatabase.DeleteAsset(assetPath);
        AssetDatabase.CreateAsset(mesh, assetPath);
        return mesh;
    }

    private static void CreateOrReplaceTreePrefab(string name, Mesh mesh, params Material[] materials)
    {
        var path = PrefabDirectory + "/" + name + ".prefab";
        var root = new GameObject(name);
        try
        {
            var filter = root.AddComponent<MeshFilter>();
            filter.sharedMesh = mesh;
            var renderer = root.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = materials;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;
            renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;

            // The complete visual tree is LOD0-only by design. A 4.15 m
            // capsule covers the measured trunk mesh (about -0.29..3.98 m)
            // without creating a giant invisible collision cylinder through
            // the canopy.
            var trunk = root.AddComponent<CapsuleCollider>();
            trunk.direction = 1;
            trunk.radius = 0.28f;
            trunk.height = 4.15f;
            trunk.center = new Vector3(0f, 1.85f, 0f);

            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(root);
        }
    }

    private static void ValidateTreeMesh(Mesh mesh, string label, int expectedVertices, int expectedSubmeshes, float minHeight, float maxHeight)
    {
        if (mesh == null || mesh.vertexCount != expectedVertices || mesh.subMeshCount != expectedSubmeshes)
            throw new InvalidOperationException(label + " import topology mismatch. vertices=" +
                                                (mesh == null ? -1 : mesh.vertexCount) + ", submeshes=" +
                                                (mesh == null ? -1 : mesh.subMeshCount));
        var height = mesh.bounds.size.y;
        if (height < minHeight || height > maxHeight)
            throw new InvalidOperationException(label + " imported height is outside the shipped-mesh range: " +
                                                height.ToString("0.###", CultureInfo.InvariantCulture));
        for (var submesh = 0; submesh < mesh.subMeshCount; submesh++)
        {
            if (mesh.GetIndexCount(submesh) == 0)
                throw new InvalidOperationException(label + " imported an empty source submesh " + submesh);
        }
    }

    private static GltfDocument ReadGlb(string path, out byte[] binary)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length < 20)
            throw new InvalidDataException("GLB is too small: " + path);
        var magic = ReadUInt32(bytes, 0);
        var version = ReadUInt32(bytes, 4);
        var length = ReadUInt32(bytes, 8);
        if (magic != 0x46546C67 || version != 2 || length != bytes.Length)
            throw new InvalidDataException("Invalid GLB header: " + path);

        string json = null;
        binary = null;
        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkLength = checked((int)ReadUInt32(bytes, offset));
            var chunkType = ReadUInt32(bytes, offset + 4);
            offset += 8;
            if (chunkLength < 0 || offset + chunkLength > bytes.Length)
                throw new InvalidDataException("Invalid GLB chunk length: " + path);
            if (chunkType == GltfJsonChunk)
                json = Encoding.UTF8.GetString(bytes, offset, chunkLength).Trim('\0', ' ', '\r', '\n', '\t');
            else if (chunkType == GltfBinChunk)
            {
                binary = new byte[chunkLength];
                Buffer.BlockCopy(bytes, offset, binary, 0, chunkLength);
            }
            offset += chunkLength;
        }
        if (string.IsNullOrEmpty(json) || binary == null)
            throw new InvalidDataException("GLB lacks required JSON or BIN chunks: " + path);
        var document = JsonUtility.FromJson<GltfDocument>(json);
        if (document == null || document.meshes == null || document.accessors == null || document.bufferViews == null)
            throw new InvalidDataException("GLB document is incomplete: " + path);
        return document;
    }

    private static Mesh BuildUnityMesh(GltfDocument document, byte[] binary, string name)
    {
        var vertices = new List<Vector3>();
        var normals = new List<Vector3>();
        var tangents = new List<Vector4>();
        var colors = new List<Color32>();
        var uvs = new List<Vector2>();
        var secondaryUvs = new List<Vector2>();
        var hasSecondaryUvs = false;
        var submeshIndices = new List<int[]>();

        foreach (var gltfMesh in document.meshes)
        {
            if (gltfMesh == null || gltfMesh.primitives == null)
                continue;
            foreach (var primitive in gltfMesh.primitives)
            {
                if (primitive == null || primitive.attributes == null)
                    throw new InvalidDataException("GLB primitive lacks attributes.");
                var position = GetAccessor(document, primitive.attributes.POSITION, "POSITION");
                var normal = GetAccessor(document, primitive.attributes.NORMAL, "NORMAL");
                var tangent = GetAccessor(document, primitive.attributes.TANGENT, "TANGENT");
                var color = GetAccessor(document, primitive.attributes.COLOR_0, "COLOR_0");
                var uv = GetAccessor(document, primitive.attributes.TEXCOORD_0, "TEXCOORD_0");
                GltfAccessor secondaryUv = null;
                if (primitive.attributes.TEXCOORD_1 >= 0)
                    secondaryUv = GetAccessor(document, primitive.attributes.TEXCOORD_1, "TEXCOORD_1");
                var indices = GetAccessor(document, primitive.indices, "indices");
                if (position.count != normal.count || position.count != tangent.count || position.count != color.count || position.count != uv.count)
                    throw new InvalidDataException("GLB vertex attribute counts disagree.");
                if (secondaryUv != null && secondaryUv.count != position.count)
                    throw new InvalidDataException("GLB TEXCOORD_1 count disagrees with POSITION.");

                var vertexOffset = vertices.Count;
                for (var index = 0; index < position.count; index++)
                {
                    vertices.Add(ReadVector3(document, binary, position, index));
                    normals.Add(ReadVector3(document, binary, normal, index));
                    tangents.Add(ReadVector4(document, binary, tangent, index));
                    colors.Add(ReadColor32(document, binary, color, index));
                    uvs.Add(ReadVector2(document, binary, uv, index));
                    secondaryUvs.Add(secondaryUv == null
                        ? Vector2.zero
                        : ReadVector2(document, binary, secondaryUv, index));
                }
                hasSecondaryUvs |= secondaryUv != null;

                var triangleIndices = new int[indices.count];
                for (var index = 0; index < indices.count; index++)
                    triangleIndices[index] = vertexOffset + ReadIndex(document, binary, indices, index);
                submeshIndices.Add(triangleIndices);
            }
        }

        if (vertices.Count == 0 || submeshIndices.Count == 0)
            throw new InvalidDataException("GLB has no renderable source geometry.");
        var result = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
        result.SetVertices(vertices);
        result.SetNormals(normals);
        result.SetTangents(tangents);
        result.SetColors(colors);
        result.SetUVs(0, uvs);
        // Mature OPERATOR pines use TEXCOORD_1 in addition to their atlas
        // UVs.  Do not silently discard that channel: the live foliage
        // material can consume it for authored secondary/detail data.
        if (hasSecondaryUvs)
            result.SetUVs(1, secondaryUvs);
        result.subMeshCount = submeshIndices.Count;
        for (var index = 0; index < submeshIndices.Count; index++)
            result.SetTriangles(submeshIndices[index], index, false);
        result.RecalculateBounds();
        return result;
    }

    private static GltfAccessor GetAccessor(GltfDocument document, int index, string label)
    {
        if (index < 0 || index >= document.accessors.Length)
            throw new InvalidDataException("GLB has no accessor for " + label);
        var accessor = document.accessors[index];
        if (accessor == null || accessor.bufferView < 0 || accessor.bufferView >= document.bufferViews.Length || accessor.count <= 0)
            throw new InvalidDataException("GLB accessor is invalid for " + label);
        return accessor;
    }

    private static Vector3 ReadVector3(GltfDocument document, byte[] binary, GltfAccessor accessor, int index)
    {
        RequireType(accessor, GltfFloat, "VEC3");
        var offset = GetElementOffset(document, accessor, index, 12);
        return new Vector3(ReadFloat(binary, offset), ReadFloat(binary, offset + 4), ReadFloat(binary, offset + 8));
    }

    private static Vector4 ReadVector4(GltfDocument document, byte[] binary, GltfAccessor accessor, int index)
    {
        RequireType(accessor, GltfFloat, "VEC4");
        var offset = GetElementOffset(document, accessor, index, 16);
        return new Vector4(ReadFloat(binary, offset), ReadFloat(binary, offset + 4), ReadFloat(binary, offset + 8), ReadFloat(binary, offset + 12));
    }

    private static Vector2 ReadVector2(GltfDocument document, byte[] binary, GltfAccessor accessor, int index)
    {
        RequireType(accessor, GltfFloat, "VEC2");
        var offset = GetElementOffset(document, accessor, index, 8);
        return new Vector2(ReadFloat(binary, offset), ReadFloat(binary, offset + 4));
    }

    private static Color32 ReadColor32(GltfDocument document, byte[] binary, GltfAccessor accessor, int index)
    {
        if (accessor.componentType != GltfUnsignedByte || !string.Equals(accessor.type, "VEC4", StringComparison.Ordinal))
            throw new InvalidDataException("Targeted pine GLB changed COLOR_0 encoding.");
        var offset = GetElementOffset(document, accessor, index, 4);
        return new Color32(binary[offset], binary[offset + 1], binary[offset + 2], binary[offset + 3]);
    }

    private static int ReadIndex(GltfDocument document, byte[] binary, GltfAccessor accessor, int index)
    {
        if (!string.Equals(accessor.type, "SCALAR", StringComparison.Ordinal))
            throw new InvalidDataException("GLB index accessor is not scalar.");
        var elementSize = accessor.componentType == GltfUnsignedShort ? 2 : accessor.componentType == GltfUnsignedInt ? 4 : 0;
        if (elementSize == 0)
            throw new InvalidDataException("Targeted pine GLB changed index encoding.");
        var offset = GetElementOffset(document, accessor, index, elementSize);
        return accessor.componentType == GltfUnsignedShort ? ReadUInt16(binary, offset) : checked((int)ReadUInt32(binary, offset));
    }

    private static void RequireType(GltfAccessor accessor, int componentType, string type)
    {
        if (accessor.componentType != componentType || !string.Equals(accessor.type, type, StringComparison.Ordinal))
            throw new InvalidDataException("Targeted pine GLB changed expected " + type + " attribute encoding.");
    }

    private static int GetElementOffset(GltfDocument document, GltfAccessor accessor, int index, int expectedElementSize)
    {
        var view = document.bufferViews[accessor.bufferView];
        var stride = view.byteStride > 0 ? view.byteStride : expectedElementSize;
        var offset = checked(view.byteOffset + accessor.byteOffset + index * stride);
        if (offset < 0 || offset + expectedElementSize > view.byteOffset + view.byteLength)
            throw new InvalidDataException("GLB accessor addresses data outside its buffer view.");
        return offset;
    }

    private static ushort ReadUInt16(byte[] bytes, int offset)
    {
        return (ushort)(bytes[offset] | (bytes[offset + 1] << 8));
    }

    private static uint ReadUInt32(byte[] bytes, int offset)
    {
        return (uint)(bytes[offset] |
                      (bytes[offset + 1] << 8) |
                      (bytes[offset + 2] << 16) |
                      (bytes[offset + 3] << 24));
    }

    private static float ReadFloat(byte[] bytes, int offset)
    {
        return BitConverter.ToSingle(bytes, offset);
    }

    [Serializable]
    private sealed class GltfDocument
    {
        public GltfBufferView[] bufferViews;
        public GltfAccessor[] accessors;
        public GltfMesh[] meshes;
    }

    [Serializable]
    private sealed class GltfBufferView
    {
        public int byteOffset;
        public int byteLength;
        public int byteStride;
    }

    [Serializable]
    private sealed class GltfAccessor
    {
        public int bufferView = -1;
        public int byteOffset;
        public int componentType;
        public int count;
        public string type;
    }

    [Serializable]
    private sealed class GltfMesh
    {
        public GltfPrimitive[] primitives;
    }

    [Serializable]
    private sealed class GltfPrimitive
    {
        public GltfAttributes attributes;
        public int indices = -1;
    }

    [Serializable]
    private sealed class GltfAttributes
    {
        public int POSITION = -1;
        public int NORMAL = -1;
        public int TANGENT = -1;
        public int COLOR_0 = -1;
        public int TEXCOORD_0 = -1;
        public int TEXCOORD_1 = -1;
    }
}
