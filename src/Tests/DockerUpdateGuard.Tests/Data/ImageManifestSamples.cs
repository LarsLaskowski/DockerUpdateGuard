namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Image manifest and image index samples shared by the registry client tests
/// </summary>
internal static class ImageManifestSamples
{
    #region Constants

    /// <summary>
    /// Image index of a BuildKit build with attestation manifests (real sample of ghcr.io/home-assistant/home-assistant:stable)
    /// </summary>
    public const string BuildKitIndex = """
                                        {
                                          "schemaVersion": 2,
                                          "mediaType": "application/vnd.oci.image.index.v1+json",
                                          "manifests": [
                                            {
                                              "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                              "digest": "sha256:fbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                                              "size": 4488,
                                              "platform": {
                                                "architecture": "amd64",
                                                "os": "linux"
                                              }
                                            },
                                            {
                                              "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                              "digest": "sha256:74ce6925ef89e320a513225ca1ceb74ee90879400cd9fc89303e7bf420ea630f",
                                              "size": 838,
                                              "annotations": {
                                                "vnd.docker.reference.digest": "sha256:fbbd521bd989893b6c350877d17e1eb1126b6a1bfb715c28e6945f1c82ae0093",
                                                "vnd.docker.reference.type": "attestation-manifest"
                                              },
                                              "platform": {
                                                "architecture": "unknown",
                                                "os": "unknown"
                                              }
                                            },
                                            {
                                              "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                              "digest": "sha256:ee500645d61b5483d0b05eebd4f2de22c390618ec178df0e1114a77d40d6d650",
                                              "size": 4488,
                                              "platform": {
                                                "architecture": "arm64",
                                                "os": "linux"
                                              }
                                            },
                                            {
                                              "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                              "digest": "sha256:9902d80d91773d0f4147cc401bb19ea03637c1e80a5f6f4e8334be1c493e2623",
                                              "size": 838,
                                              "annotations": {
                                                "vnd.docker.reference.digest": "sha256:ee500645d61b5483d0b05eebd4f2de22c390618ec178df0e1114a77d40d6d650",
                                                "vnd.docker.reference.type": "attestation-manifest"
                                              },
                                              "platform": {
                                                "architecture": "unknown",
                                                "os": "unknown"
                                              }
                                            }
                                          ]
                                        }
                                        """;

    /// <summary>
    /// Example image manifest of the OCI image specification v1.1.0 (<c>manifest.md</c>) with the placeholder <c>CONFIG</c>
    /// as the value of <c>config</c>, where the tests insert the descriptor or the value that is not an object
    /// </summary>
    public const string OciExampleManifest = """
                                             {
                                               "schemaVersion": 2,
                                               "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                               "config": CONFIG,
                                               "layers": [
                                                 {
                                                   "mediaType": "application/vnd.oci.image.layer.v1.tar+gzip",
                                                   "digest": "sha256:9834876dcfb05cb167a5c24953eba58c4ac89b1adf57f28f2f9d09af107ee8f0",
                                                   "size": 32654
                                                 },
                                                 {
                                                   "mediaType": "application/vnd.oci.image.layer.v1.tar+gzip",
                                                   "digest": "sha256:3c3a4604a545cdc127456d94e421cd355bca5b528f4a9c1905b15da2eb4a4c6b",
                                                   "size": 16724
                                                 },
                                                 {
                                                   "mediaType": "application/vnd.oci.image.layer.v1.tar+gzip",
                                                   "digest": "sha256:ec4b8955958665577945c89419d1af06b5f7636b4ac3da7f12184802ad867736",
                                                   "size": 73109
                                                 }
                                               ],
                                               "subject": {
                                                 "mediaType": "application/vnd.oci.image.manifest.v1+json",
                                                 "digest": "sha256:5b0bcabd1ed22e9fb1310cf6c2dec7cdef19f0ad69efa1f392e94a4333501270",
                                                 "size": 7682
                                               },
                                               "annotations": {
                                                 "com.example.key1": "value1",
                                                 "com.example.key2": "value2"
                                               }
                                             }
                                             """;

    /// <summary>
    /// Descriptor of the configuration blob of the OCI example manifest (<c>manifest.md</c>), the usual value of its <c>config</c>
    /// </summary>
    public const string OciExampleConfigDescriptor = """
                                                     {
                                                       "mediaType": "application/vnd.oci.image.config.v1+json",
                                                       "digest": "sha256:b5b2b2c507a0944348e0303114d8d93aaaa081732b86451d9bce1f432a537bc7",
                                                       "size": 7023
                                                     }
                                                     """;

    #endregion // Constants

    #region Static methods

    /// <summary>
    /// Create the OCI example manifest with a given value of <c>config</c>
    /// </summary>
    /// <param name="configJson">JSON of the <c>config</c> value</param>
    /// <returns>Manifest JSON</returns>
    public static string CreateOciExampleManifest(string configJson)
    {
        return OciExampleManifest.Replace("CONFIG", configJson, StringComparison.Ordinal);
    }

    #endregion // Static methods
}