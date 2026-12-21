"""Publish only aggregate counts from a clean CI build, never raw Maven output."""
from pathlib import Path
import sys
import xml.etree.ElementTree as ET

# Reuse the output audit only. Docker CI never invokes the local Podman launcher.
from verify_podman import check_outputs


SUITES = {
    "surefire": {
        "DatabaseSmokeTest": {"migrationIsValidAndIdempotent", "rejectsWrongPassword",
                              "readinessTracksDatabaseAvailability", "detectsChecksumMismatch"},
        "HealthEndpointTest": {"healthEndpointsAreUp"},
        "support.RuntimeSelectionTest": {"refusesFallbackBeforeStartingPostgres"},
    },
    "failsafe": {
        "HealthEndpointIT": {"healthEndpointsAreUp"},
        "PackagedStartupIT": {"conflictingSourcesCannotRedirectMigration"} |
                             {f"invalidSettings(String)[{i}]" for i in range(1, 12)},
    },
}


def report_counts(target):
    counts = {}
    for phase, required in SUITES.items():
        missing = {(f"io.github.qreitos.projectzone.backend.{name}", method)
                   for name, methods in required.items() for method in methods}
        total = 0
        for path in (target / f"{phase}-reports").glob("TEST-*.xml"):
            suite = ET.parse(path).getroot()
            cases = suite.findall("testcase")
            if (suite.tag != "testsuite" or not cases or suite.get("tests") != str(len(cases))
                    or any(suite.get(key) != "0" for key in ("errors", "failures", "skipped"))
                    or any(case.find(tag) is not None for case in cases
                           for tag in ("error", "failure", "skipped"))):
                raise ValueError(f"{phase}: incomplete or unsuccessful test suite")
            for case in cases:
                if case.get("classname") == suite.get("name"):
                    missing.discard((case.get("classname"), case.get("name")))
            total += len(cases)
        if missing:
            raise ValueError(f"{phase}: missing required test cases")
        counts[phase] = total
    if not (target / "quarkus-app/quarkus-run.jar").is_file():
        raise ValueError("Missing Quarkus fast-jar")
    return counts


def main(audit, result):
    # Archive and XML parser errors may include input from a build. Fail closed.
    try:
        return summarize(audit, result)
    except Exception:
        print("Build audit or test report validation failed. Output withheld.", file=sys.stderr)
        return result or 1


def summarize(audit, result):
    target = Path("target")
    log = audit / "build.log"
    check_outputs(log, audit / "fingerprints", target, result == 0)
    if result:
        print(f"Maven clean verify failed (exit {result}).")
        # Report known failure categories without disclosing arbitrary log text.
        data = log.read_bytes()
        for marker in (b"Could not resolve", b"Could not transfer", b"COMPILATION ERROR",
                       b"Could not find a valid Docker environment", b"Container startup failed",
                       b"maven-surefire-plugin", b"maven-failsafe-plugin"):
            if marker in data:
                print(marker.decode())
        return result
    counts = report_counts(target)
    print("### Backend tests")
    for phase, total in counts.items():
        print(f"- {phase}: {total} passed")
    print("- Quarkus fast-jar verified")
    return 0


if __name__ == "__main__":
    sys.exit(main(Path(sys.argv[1]), int(sys.argv[2])))
