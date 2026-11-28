namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Docker Hub answer samples shared by the Docker Hub client tests
/// </summary>
internal static class DockerHubSamples
{
    #region Constants

    /// <summary>
    /// Tag record of library/nginx:1.27 as Docker Hub answers it, with the index digest and 16 platform images
    /// </summary>
    public const string NginxTagRecord = """
                                         {
                                           "creator": 1000001,
                                           "id": 2000001,
                                           "images": [
                                             {
                                               "architecture": "amd64",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:fafd5f55296511cd0f1c991efa0cb85f323449bf643f3b6d760c6542f020d6e5",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 72385735,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:39:48.997864562Z",
                                               "last_pushed": "2025-06-11T02:50:31.976260939Z"
                                             },
                                             {
                                               "architecture": "ppc64le",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:2b224f2786060b77e5d5cc376b98dbb6cf062353c77828bf426ca1eab526b714",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 77112565,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:30.624726543Z",
                                               "last_pushed": "2025-06-11T02:50:39.023850661Z"
                                             },
                                             {
                                               "architecture": "386",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:2c1ee2371c776670cebad7f4fee298ed8979fdfc18d2c1bc49f17c35754259f2",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 70752364,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:42:02.816939936Z",
                                               "last_pushed": "2025-06-11T02:50:36.765226619Z"
                                             },
                                             {
                                               "architecture": "s390x",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:89525ec29fd002ada8f7981d7a8aad5bed01a651b78b6d1a3b3228616d2d7432",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 67079716,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:32.100565519Z",
                                               "last_pushed": "2025-06-11T02:50:40.169275984Z"
                                             },
                                             {
                                               "architecture": "arm",
                                               "features": "",
                                               "variant": "v7",
                                               "digest": "sha256:ee5d7cac6f3353e0d19fb011d62d827c982b9a52aefac04976b8cc4ccb879f18",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 60839639,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:26.144833752Z",
                                               "last_pushed": "2025-06-11T02:50:34.305457622Z"
                                             },
                                             {
                                               "architecture": "arm64",
                                               "features": "",
                                               "variant": "v8",
                                               "digest": "sha256:e6017bb25206300fa159619f19498e0d682d0b48eed71fbdb08064b29888b103",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 68836550,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:47:45.973511627Z",
                                               "last_pushed": "2025-06-11T02:50:35.475196172Z"
                                             },
                                             {
                                               "architecture": "arm",
                                               "features": "",
                                               "variant": "v5",
                                               "digest": "sha256:6dc08a9d8ed62c0899d1406e851727cad3ce7cf13aa946f6def77730325d273a",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 62449779,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:44:06.685297744Z",
                                               "last_pushed": "2025-06-11T02:50:33.144415454Z"
                                             },
                                             {
                                               "architecture": "mips64le",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:6c8dff1ca002b67bb2392d8bc33e9760f51cc2d3fa63236d1a82208c70e6d96e",
                                               "os": "linux",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 68463646,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:29.509366026Z",
                                               "last_pushed": "2025-06-11T02:50:37.890754646Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:e3cd88cafe07d9dd9ca698e8c6770339833becbce9d7f4e68b78fb41c7290f89",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3140486,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:42:48.497862322Z",
                                               "last_pushed": "2025-06-11T02:50:32.651881983Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:c1c20d1dc1645062ceacf7c5ab5a02215f0a60b2c3b555f017b588ee14d6a8dc",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3171338,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:31.496823459Z",
                                               "last_pushed": "2025-06-11T02:50:39.675595297Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:14d270d21aee97e3437c4a3f8ff8a971b3a0f84f87293e09f9f23d3fa5994895",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3164653,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:25.758547819Z",
                                               "last_pushed": "2025-06-11T02:50:33.81028788Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:6e05297f9f1642d52fe23d86291a17c2ad2f63b5ca0e57c9313244fec9f2d3ab",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3151210,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:32.866496605Z",
                                               "last_pushed": "2025-06-11T02:50:40.710789776Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:dc76e1be1d3f71c6cd1ab71f63f4c2bdcd57a1a3d8766b4305142ef54bdbdf52",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3163313,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:26.776553759Z",
                                               "last_pushed": "2025-06-11T02:50:34.883081994Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:d0825145bf4d3eb9d429ca6828b5ed03bddee8e960bb4ff339868a68ed2f5d00",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3141113,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:42:17.483869833Z",
                                               "last_pushed": "2025-06-11T02:50:36.163660903Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:f7f935273ac271a41b14c1a8d1b917cf7274d54b2c3828179a39a37a573f06f1",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 3156295,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:29.105380894Z",
                                               "last_pushed": "2025-06-11T02:50:37.41967497Z"
                                             },
                                             {
                                               "architecture": "unknown",
                                               "features": "",
                                               "variant": null,
                                               "digest": "sha256:b7112e1503da38fc6625d14e69fe40ae3c4b96cc048b7f63258109032f1c6b44",
                                               "os": "unknown",
                                               "os_features": "",
                                               "os_version": null,
                                               "size": 34507,
                                               "status": "active",
                                               "last_pulled": "2026-11-14T17:27:30.228487027Z",
                                               "last_pushed": "2025-06-11T02:50:38.556672619Z"
                                             }
                                           ],
                                           "last_updated": "2025-06-11T02:51:15.256329Z",
                                           "last_updater": 1000001,
                                           "last_updater_username": "example-user",
                                           "name": "1.27",
                                           "repository": 3000001,
                                           "full_size": 72385735,
                                           "v2": true,
                                           "tag_status": "active",
                                           "tag_last_pulled": "2026-11-14T17:47:45.973511627Z",
                                           "tag_last_pushed": "2025-06-11T02:51:15.256329Z",
                                           "media_type": "application/vnd.oci.image.index.v1+json",
                                           "content_type": "image",
                                           "digest": "sha256:6784fb0834aa7dbbe12e3d7471e69c290df3e6ba810dc38b34ae33d3c1c05f7d"
                                         }
                                         """;

    #endregion // Constants
}