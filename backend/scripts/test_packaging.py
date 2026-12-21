"""Direct Maven regression tests. Use only a temporary project and the populated Maven cache."""
import hashlib
import os
from pathlib import Path
import shutil
import subprocess
import tempfile
import unittest
import uuid

from verify_podman import check_outputs


class PackagingTest(unittest.TestCase):
    def setUp(self):
        temporary = tempfile.TemporaryDirectory(prefix="zone-package-", dir="/tmp")
        self.addCleanup(temporary.cleanup)
        self.home = Path(temporary.name)
        self.project = self.home / "backend"
        backend = Path(__file__).resolve().parents[1]
        shutil.copytree(backend / "src", self.project / "src")
        for name in ("pom.xml", "mvnw", ".mvn/wrapper/maven-wrapper.properties"):
            path = self.project / name
            path.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(backend / name, path)
        self.audit = self.home / "audit"
        self.audit.mkdir()
        self.datasource = str(uuid.uuid4())
        self.flyway = str(uuid.uuid4())
        for value in (self.datasource, self.flyway):
            (self.audit / hashlib.sha256(value.encode()).hexdigest()).touch()

    def build(self, *args, rejected=True):
        repo = Path.home() / ".m2"
        env = dict(PATH=os.environ["PATH"], HOME=str(self.home), MAVEN_USER_HOME=str(repo),
                   JAVA_TOOL_OPTIONS=f"-Duser.home={self.home} -Djava.io.tmpdir={self.home}")
        log = self.home / "build.log"
        with log.open("wb") as stream:
            result = subprocess.run(["./mvnw", "-o", "-B", "-ntp", f"-Dmaven.repo.local={repo}/repository",
                                     "-DskipTests", *args], env=env, cwd=self.project,
                                    stdout=stream, stderr=subprocess.STDOUT, timeout=300)
        target = self.project / "target"
        check_outputs(log, self.audit, target, result.returncode == 0)
        if rejected:
            self.assertNotEqual(0, result.returncode)
            self.assertTrue(b"External properties rejected during packaging" in log.read_bytes())
            self.assertFalse((target / "quarkus-app/quarkus/generated-bytecode.jar").exists())
        else:
            self.assertEqual(0, result.returncode)

    def test_package_rejects_base_and_profile_files(self):
        config = self.project / "config"
        config.mkdir()
        (config / "application.properties").write_text(f"quarkus.flyway.password={self.flyway}\n")
        (config / "application-prod.properties").write_text(f"quarkus.datasource.password={self.datasource}\n")
        self.build("package")

    def test_verify_rejects_explicit_location(self):
        external = self.home / "external.properties"
        external.write_text(f"quarkus.datasource.password={self.datasource}\n"
                            f"quarkus.flyway.password={self.flyway}\n")
        self.build("clean", "verify", f"-Dquarkus.config.locations={external.as_uri()}")

    def test_clean_build_does_not_record_dotenv(self):
        (self.project / ".env").write_text(f"QUARKUS_DATASOURCE_PASSWORD={self.datasource}\n"
                                            f"QUARKUS_FLYWAY_PASSWORD={self.flyway}\n")
        self.build("clean", "package", rejected=False)


if __name__ == "__main__":
    unittest.main()
