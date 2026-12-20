#!/usr/bin/env python3
"""Verify that the packed tool is discovered and used by a real NuGet restore."""

import base64
import http.server
import os
from pathlib import Path
import shutil
import ssl
import subprocess
import sys
import tempfile
import threading
import zipfile
from xml.etree import ElementTree


def run(command, env):
    with tempfile.TemporaryFile(mode="w+") as stdout, tempfile.TemporaryFile(mode="w+") as stderr:
        try:
            result = subprocess.run(command, env=env, stdout=stdout, stderr=stderr, timeout=120)
        except subprocess.TimeoutExpired as error:
            stdout.seek(0)
            stderr.seek(0)
            raise RuntimeError(
                f"Command timed out: {command[0]}\n{stdout.read()}\n{stderr.read()}"
            ) from error
        if result.returncode:
            stdout.seek(0)
            stderr.seek(0)
            raise RuntimeError(f"Command failed: {command[0]}\n{stdout.read()}\n{stderr.read()}")


def main(package_path):
    with zipfile.ZipFile(package_path) as archive:
        manifest = ElementTree.fromstring(archive.read("CredentialProvider.Pass.nuspec"))
        version = manifest.findtext("{*}metadata/{*}version")
        if not version:
            raise RuntimeError("The package manifest does not specify a version")

    with tempfile.TemporaryDirectory(prefix="credential-provider-tool-test-") as directory:
        root = Path(directory)
        home = root / "home"
        home.mkdir()
        tools = home / ".dotnet" / "tools"
        binaries = root / "bin"
        binaries.mkdir()

        dotnet = shutil.which("dotnet")
        if not dotnet:
            raise RuntimeError("dotnet is not available on PATH")
        env = os.environ.copy()
        for name in list(env):
            if name.startswith("NUGET_") or name == "VSS_NUGET_EXTERNAL_FEED_ENDPOINTS":
                env.pop(name)
        env.update({
            "HOME": str(home),
            "DOTNET_CLI_HOME": str(home),
            "NUGET_PACKAGES": str(root / "packages"),
            "PATH": os.pathsep.join((str(tools), str(binaries), str(Path(dotnet).parent), os.defpath)),
            "NO_PROXY": "localhost,127.0.0.1",
            "no_proxy": "localhost,127.0.0.1",
        })

        run([
            dotnet, "tool", "install", "CredentialProvider.Pass",
            "--global", "--source", str(package_path.parent),
            "--version", version,
        ], env)
        if not (tools / "nuget-plugin-pass").is_file():
            raise RuntimeError("The installed tool shim is missing")

        fake_pass = binaries / "pass"
        fake_pass.write_text(
            "#!/bin/sh\n"
            "case \"$1:$2\" in\n"
            "  show:test/user) printf '%s\\n' 'test-user' ;;\n"
            "  show:test/password) printf '%s\\n' 'test-password' ;;\n"
            "  *) exit 1 ;;\n"
            "esac\n",
            encoding="utf-8",
        )
        fake_pass.chmod(0o700)

        certificate = root / "localhost.crt"
        private_key = root / "localhost.key"
        run([
            "openssl", "req", "-x509", "-newkey", "rsa:2048", "-nodes", "-days", "1",
            "-keyout", str(private_key), "-out", str(certificate), "-subj", "/CN=localhost",
            "-addext", "subjectAltName=DNS:localhost",
        ], env)
        env["SSL_CERT_FILE"] = str(certificate)

        package = root / "testpackage.nupkg"
        with zipfile.ZipFile(package, "w") as archive:
            archive.writestr(
                "Test.Package.nuspec",
                '<?xml version="1.0"?><package><metadata>'
                '<id>Test.Package</id><version>1.0.0</version>'
                '<authors>Test</authors><description>Test package</description>'
                '</metadata></package>',
            )
            archive.writestr("lib/net10.0/_._", "")

        expected_auth = "Basic " + base64.b64encode(b"test-user:test-password").decode("ascii")
        authenticated = threading.Event()

        class Handler(http.server.BaseHTTPRequestHandler):
            def do_GET(self):
                if self.path == "/v3/index.json":
                    if self.headers.get("Authorization") != expected_auth:
                        self.send_response(401)
                        self.send_header("WWW-Authenticate", 'Basic realm="test"')
                        self.end_headers()
                        return
                    authenticated.set()
                    body = (
                        '{"version":"3.0.0","resources":[{"@id":'
                        f'"https://localhost:{self.server.server_port}/flat/",'
                        '"@type":"PackageBaseAddress/3.0.0"}]}'
                    ).encode()
                elif self.path == "/flat/test.package/index.json":
                    body = b'{"versions":["1.0.0"]}'
                elif self.path == "/flat/test.package/1.0.0/test.package.1.0.0.nupkg":
                    body = package.read_bytes()
                else:
                    self.send_error(404)
                    return
                self.send_response(200)
                self.send_header("Content-Length", str(len(body)))
                self.end_headers()
                self.wfile.write(body)

            def log_message(self, format, *args):
                pass

        server = http.server.ThreadingHTTPServer(("127.0.0.1", 0), Handler)
        context = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        context.load_cert_chain(certificate, private_key)
        server.socket = context.wrap_socket(server.socket, server_side=True)
        thread = threading.Thread(target=server.serve_forever)
        thread.start()
        try:
            url = f"https://localhost:{server.server_port}/v3/index.json"
            config = root / "NuGet.Config"
            config.write_text(
                '<configuration><packageSources><clear />'
                f'<add key="test" value="{url}" /></packageSources>'
                '<passCredentials><add key="test" '
                f'value="{url}" username="test/user" password="test/password" />'
                '</passCredentials></configuration>',
                encoding="utf-8",
            )
            env["NUGET_PASS_CONFIG_FILE"] = str(config)
            project = root / "Test.csproj"
            project.write_text(
                '<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>'
                '<TargetFramework>net10.0</TargetFramework></PropertyGroup>'
                '<ItemGroup><PackageReference Include="Test.Package" Version="1.0.0" />'
                '</ItemGroup></Project>',
                encoding="utf-8",
            )
            run([dotnet, "restore", str(project), "--configfile", str(config), "--no-http-cache"], env)
            if not authenticated.is_set():
                raise RuntimeError("The local feed did not receive the expected plugin credentials")
            run([dotnet, "tool", "uninstall", "--global", "CredentialProvider.Pass"], env)
            if (tools / "nuget-plugin-pass").exists():
                raise RuntimeError("The tool shim still exists after uninstall")
        finally:
            server.shutdown()
            server.server_close()
            thread.join()
        print("Tool installation, PATH discovery, authenticated restore, and uninstall passed.")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        raise SystemExit("Usage: python3 tests/tool_installation.py <package.nupkg>")
    main(Path(sys.argv[1]).resolve())
