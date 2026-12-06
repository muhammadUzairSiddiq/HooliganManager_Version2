using UnityEditor;

/// <summary>
/// Import settings for the Blender-built props in Resources/HooliganProps:
/// mobile-friendly (compressed, no animation, no colliders/normals work) and readable so
/// MatchdayDressing can static-batch them at runtime.
/// </summary>
sealed class HooliganPropsImporter : AssetPostprocessor
{
    void OnPreprocessModel()
    {
        if (!assetPath.Replace('\\', '/').Contains("/Resources/HooliganProps/")) return;
        var importer = (ModelImporter)assetImporter;
        importer.isReadable = true;
        importer.meshCompression = ModelImporterMeshCompression.Medium;
        importer.optimizeMeshPolygons = true;
        importer.optimizeMeshVertices = true;
        importer.addCollider = false;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.importCameras = false;
        importer.importLights = false;
        importer.importBlendShapes = false;
        importer.generateSecondaryUV = false;
        importer.importNormals = ModelImporterNormals.Import;
        importer.importTangents = ModelImporterTangents.None;
    }
}
