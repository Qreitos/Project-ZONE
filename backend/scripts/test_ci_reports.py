"""Synthetic CI fixtures. No Docker daemon or Maven installation required."""
from contextlib import chdir, redirect_stderr, redirect_stdout
from io import StringIO
from pathlib import Path
import tempfile
import unittest
import xml.etree.ElementTree as ET
import zipfile

from ci_reports import main, report_counts


class ReportTest(unittest.TestCase):
    def setUp(self):
        tmp = tempfile.TemporaryDirectory()
        self.addCleanup(tmp.cleanup)
        self.root = Path(tmp.name)
        self.target = self.root / "target"
        self.jar = self.target / "quarkus-app/quarkus-run.jar"
        self.jar.parent.mkdir(parents=True)
        with zipfile.ZipFile(self.jar, "w") as archive:
            archive.writestr("META-INF/MANIFEST.MF", "Manifest-Version: 1.0\n")
        suites = {
            "surefire": {
                "HealthEndpointTest": ["healthEndpointsAreUp"],
                "DatabaseSmokeTest": ["migrationIsValidAndIdempotent", "rejectsWrongPassword",
                                      "readinessTracksDatabaseAvailability", "detectsChecksumMismatch"],
                "support.RuntimeSelectionTest": ["refusesFallbackBeforeStartingPostgres"],
            },
            "failsafe": {
                "HealthEndpointIT": ["healthEndpointsAreUp"],
                "PackagedStartupIT": ["conflictingSourcesCannotRedirectMigration"] +
                                     [f"invalidSettings(String)[{i}]" for i in range(1, 12)],
            },
        }
        for phase, classes in suites.items():
            directory = self.target / f"{phase}-reports"
            directory.mkdir()
            for name, methods in classes.items():
                suite = ET.Element("testsuite", name=f"io.github.qreitos.projectzone.backend.{name}",
                                   tests=str(len(methods)), failures="0", errors="0", skipped="0")
                for method in methods:
                    ET.SubElement(suite, "testcase", name=method, classname=suite.get("name"))
                ET.ElementTree(suite).write(directory / f"TEST-{name}.xml")
        self.report = self.target / "failsafe-reports/TEST-PackagedStartupIT.xml"

    def test_counts_both_phases(self):
        self.assertEqual({"surefire": 6, "failsafe": 13}, report_counts(self.target))

    def test_rejects_missing_method_or_parameter_with_consistent_counts(self):
        database = self.target / "surefire-reports/TEST-DatabaseSmokeTest.xml"
        for report in (database, self.report):
            with self.subTest(report=report.name):
                original = report.read_bytes()
                tree = ET.parse(report)
                root = tree.getroot()
                root.remove(root.findall("testcase")[-1 if report == self.report else 0])
                root.set("tests", str(len(root.findall("testcase"))))
                tree.write(report)
                with self.assertRaises(ValueError):
                    report_counts(self.target)
                report.write_bytes(original)

    def test_invalid_xml_does_not_disclose_parser_input(self):
        audit = self.root / "fingerprints"
        audit.mkdir()
        for i in range(2):
            (audit / str(i)).touch()
        (self.root / "build.log").touch()
        generated = self.jar.parent / "quarkus/generated-bytecode.jar"
        generated.parent.mkdir()
        generated.write_bytes(self.jar.read_bytes())
        self.report.write_text("<testsuite>&syntheticPrivateMarker;</testsuite>")
        with chdir(self.root), redirect_stdout(StringIO()) as out, redirect_stderr(StringIO()) as err:
            self.assertNotEqual(0, main(self.root, 0))
        self.assertNotIn("syntheticPrivateMarker", out.getvalue() + err.getvalue())

    def test_rejects_missing_required_suite(self):
        self.report.unlink()
        with self.assertRaisesRegex(ValueError, "failsafe"):
            report_counts(self.target)

    def test_rejects_empty_or_inconsistent_report(self):
        tree = ET.parse(self.report)
        for case in tree.findall("testcase"):
            tree.getroot().remove(case)
        for count in ("0", "1"):
            tree.getroot().set("tests", count)
            tree.write(self.report)
            with self.assertRaises(ValueError):
                report_counts(self.target)

    def test_rejects_failure_error_or_skip(self):
        for tag in ("failure", "error", "skipped"):
            with self.subTest(tag=tag):
                tree = ET.parse(self.report)
                case = tree.find("testcase")
                for child in list(case):
                    case.remove(child)
                ET.SubElement(case, tag)
                tree.write(self.report)
                with self.assertRaises(ValueError):
                    report_counts(self.target)

    def test_rejects_missing_package(self):
        self.jar.unlink()
        with self.assertRaisesRegex(ValueError, "fast-jar"):
            report_counts(self.target)

    def test_maven_failure_is_preserved_without_printing_log(self):
        (self.root / "fingerprints").mkdir()
        (self.root / "build.log").write_text("COMPILATION ERROR synthetic-private-marker")
        with chdir(self.root), redirect_stdout(StringIO()) as out:
            self.assertEqual(17, main(self.root, 17))
        self.assertIn("COMPILATION ERROR", out.getvalue())
        self.assertNotIn("synthetic-private-marker", out.getvalue())


if __name__ == "__main__":
    unittest.main()
