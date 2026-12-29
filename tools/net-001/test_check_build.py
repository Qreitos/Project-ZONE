import tempfile
from pathlib import Path
import unittest

from check_build import verify


class PackagedCounterTests(unittest.TestCase):
    def setUp(self):
        private = tempfile.TemporaryDirectory()
        self.addCleanup(private.cleanup)
        self.build = Path(private.name) / "WindowsClient"
        data = self.build / "Zone_Data"
        (data / "Managed").mkdir(parents=True)
        (data / "Managed/Net001.Probe.dll").touch()
        self.log = self.build / "build.log"
        self.log.write_text("ZONE result=Succeeded")
        (data / "level2").write_bytes(b"NET001 counter")
        self.assets = data / "globalgamemanagers.assets"
        self.assets.write_bytes(
            b"\x0e\0\0\0SessionCounter\0\0\x06\0\0\0Net001\0\0\x0c\0\0\0Net001.Probe")

    def test_requires_matching_script_registration_even_with_scene_and_dll(self):
        self.assets.write_bytes(b"SessionCounter")
        with self.assertRaisesRegex(ValueError, "registration"):
            verify(self.build, self.log)

    def test_rejects_missing_script_warning_even_on_success(self):
        self.log.write_text("Script attached to 'NET001 counter' in scene is missing or no valid script is attached.\n"
                            "ZONE result=Succeeded")
        with self.assertRaisesRegex(ValueError, "missing script"):
            verify(self.build, self.log)

    def test_matches_each_role_scene_index(self):
        verify(self.build, self.log)
        server = self.build.rename(self.build.with_name("LinuxServer"))
        with self.assertRaises(FileNotFoundError):
            verify(server, server / self.log.name)
        (server / "Zone_Data/level2").rename(server / "Zone_Data/level1")
        verify(server, server / self.log.name)


if __name__ == "__main__":
    unittest.main()
