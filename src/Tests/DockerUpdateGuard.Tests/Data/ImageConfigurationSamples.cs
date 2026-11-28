namespace DockerUpdateGuard.Tests.Data;

/// <summary>
/// Image configuration samples shared by the registry client tests
/// </summary>
internal static class ImageConfigurationSamples
{
    #region Constants

    /// <summary>
    /// Example image configuration of the OCI image specification v1.1.0 (<c>config.md</c>) with a generated author,
    /// with the placeholder <c>ITEM</c> as the second item of <c>config.Env</c> where the tests insert an item that is not a string
    /// </summary>
    public const string OciExampleConfiguration = """
                                                  {
                                                    "created": "2015-10-31T22:22:56.015925234Z",
                                                    "author": "Example Author <author@example.test>",
                                                    "architecture": "amd64",
                                                    "os": "linux",
                                                    "config": {
                                                      "User": "alice",
                                                      "ExposedPorts": { "8080/tcp": {} },
                                                      "Env": [
                                                        "PATH=/usr/local/sbin:/usr/local/bin:/usr/sbin:/usr/bin:/sbin:/bin",
                                                        ITEM,
                                                        "FOO=oci_is_a",
                                                        "BAR=well_written_spec"
                                                      ],
                                                      "Entrypoint": ["/bin/my-app-binary"],
                                                      "Cmd": ["--foreground", "--config", "/etc/my-app.d/default.cfg"],
                                                      "Volumes": { "/var/job-result-data": {}, "/var/log/my-app-logs": {} },
                                                      "WorkingDir": "/home/alice",
                                                      "Labels": {
                                                        "com.example.project.git.url": "https://example.com/project.git",
                                                        "com.example.project.git.commit": "45a939b2999782a3f005621a8d0f29aa387e1d6b"
                                                      }
                                                    },
                                                    "rootfs": {
                                                      "diff_ids": [
                                                        "sha256:c6f988f4874bb0add23a778f753c65efe992244e148a1d2ec2a8b664fb66bbd1",
                                                        "sha256:5f70bf18a086007016e948b04aed3b82103a36bea41755b6cddfaf10ace3c6ef"
                                                      ],
                                                      "type": "layers"
                                                    }
                                                  }
                                                  """;

    #endregion // Constants
}