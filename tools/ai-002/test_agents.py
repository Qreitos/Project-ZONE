"""Check the project Codex profiles and Git allowlist without starting Codex."""

import os
import subprocess
import tempfile
import tomllib
import unittest
from pathlib import Path


ROOT = Path(__file__).resolve().parents[2]
CODEX = ROOT / ".codex"
ROLES = {
    "researcher": ("gpt-6.2-sol", "medium"),
    "developer": ("gpt-6.3-astra", "high"),
    "tester": ("gpt-6.3-astra", "high"),
    "code-reviewer": ("gpt-6.3-astra", "high"),
    "security-reviewer": ("gpt-6.3-astra", "xhigh"),
    "architect": ("gpt-6.3-astra", "xhigh"),
}
APPROVED = {".codex/config.toml"} | {
    f".codex/agents/{name}.toml" for name in ROLES
}


class ProjectAgentsTest(unittest.TestCase):
    def test_project_only_sets_concurrency_limit(self):
        with (CODEX / "config.toml").open("rb") as stream:
            config = tomllib.load(stream)
        self.assertEqual(config, {"agents": {"max_concurrent_threads_per_session": 3}})

    def test_role_profiles(self):
        directory = CODEX / "agents"
        self.assertEqual(len(list(directory.glob("*.toml"))), len(ROLES))
        for name, settings in ROLES.items():
            with self.subTest(role=name):
                with (directory / f"{name}.toml").open("rb") as stream:
                    role = tomllib.load(stream)
                self.assertEqual(set(role), {
                    "name", "description", "developer_instructions",
                    "model", "model_reasoning_effort",
                })
                self.assertEqual(role["name"], name)
                self.assertEqual((role["model"], role["model_reasoning_effort"]), settings)
                self.assertTrue(role["description"].strip())
                instructions = role["developer_instructions"]
                self.assertIn("AGENTS.md", instructions)
                self.assertIn("Stop and", instructions)
                self.assertIn("Report in Slovak", instructions)

    def test_git_exposes_only_approved_files(self):
        private = {
            ".codex/auth.json", ".codex/.env.example", ".codex/config.local.toml",
            ".codex/sessions/example.jsonl", ".codex/agents/local.toml",
            ".codex/agents/tester.toml.bak", ".codex/agents/nested/tester.toml",
            ".codex/agents/.env.sample", ".codex/hooks.json",
            "nested/.codex/config.toml", "nested/.codex/agents/tester.toml",
            ".agents/tester.toml", ".aws/credentials", ".env",
        }
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            # Keep the caller's repository, index, config and hooks out of the fixture.
            env = {"PATH": os.environ["PATH"], "HOME": tmp,
                   "GIT_CONFIG_NOSYSTEM": "1", "GIT_CONFIG_GLOBAL": os.devnull}
            subprocess.run(["git", "init", "-q", "--template="], cwd=root,
                           env=env, check=True)
            (root / ".gitignore").write_bytes((ROOT / ".gitignore").read_bytes())
            for name in APPROVED | private:
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.touch()
            visible = subprocess.check_output(
                ["git", "ls-files", "--others", "--exclude-standard", "-z"],
                cwd=root, env=env, text=True,
            )
            self.assertEqual(set(visible.rstrip("\0").split("\0")), APPROVED | {".gitignore"})


if __name__ == "__main__":
    unittest.main()
