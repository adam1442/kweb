import os
import subprocess
import tempfile
import unittest
from pathlib import Path

SCRIPT = Path(__file__).resolve().parent.parent / "secret-scan.sh"
# Built at runtime so that this test file itself never contains a token-shaped string.
FAKE_TOKEN = "gh" + "p_" + "A1b2C3d4E5f6G7h8I9j0K1l2M3n4O5p6Q7r8"
FAKE_FINE_GRAINED = "github" + "_pat_" + "11ABCDEFG0123456789_abcdefghijklmnopqrstuvwxyz"


def scan(files: dict[str, str]) -> subprocess.CompletedProcess:
    with tempfile.TemporaryDirectory() as tmp:
        subprocess.run(["git", "init", "-q", tmp], check=True)
        for name, content in files.items():
            (Path(tmp) / name).write_text(content, encoding="utf-8")
        subprocess.run(["git", "-C", tmp, "add", "-A"], check=True)
        return subprocess.run(["bash", str(SCRIPT)], cwd=tmp, capture_output=True, text=True, env={**os.environ})


class SecretScanTests(unittest.TestCase):
    def test_clean_repository_passes(self):
        result = scan({"a.txt": "nothing to see"})
        self.assertEqual(result.returncode, 0)
        self.assertIn("scan clean", result.stdout)

    def test_classic_token_fails_and_is_never_printed(self):
        result = scan({"leak.txt": f"token {FAKE_TOKEN}"})
        self.assertEqual(result.returncode, 1)
        self.assertIn("leak.txt", result.stdout)
        self.assertNotIn(FAKE_TOKEN, result.stdout + result.stderr)

    def test_fine_grained_token_fails(self):
        result = scan({"leak.txt": FAKE_FINE_GRAINED})
        self.assertEqual(result.returncode, 1)

    def test_assignment_of_real_looking_value_fails(self):
        result = scan({"run.sh": "export KWEB_GH_TOKEN=" + "abcd1234efgh5678"})
        self.assertEqual(result.returncode, 1)
        self.assertIn("run.sh", result.stdout)

    def test_placeholders_and_variable_references_pass(self):
        text = "KWEB_GH_TOKEN=<your token>\nKWEB_GH_TOKEN='PLACEHOLDER_TOKEN'\nKWEB_GH_TOKEN=$OTHER\n"
        self.assertEqual(scan({"README.md": text}).returncode, 0)


if __name__ == "__main__":
    unittest.main()
