import sys
import tempfile
import unittest
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))
import check_doc_links as cdl  # noqa: E402


class CheckDocLinksTests(unittest.TestCase):
    def run_check(self, files: dict[str, str]) -> list[str]:
        with tempfile.TemporaryDirectory() as tmp:
            root = Path(tmp)
            for name, content in files.items():
                path = root / name
                path.parent.mkdir(parents=True, exist_ok=True)
                path.write_text(content, encoding="utf-8")
            md = [root / n for n in files if n.endswith(".md")]
            return cdl.check(md, root)

    def test_valid_relative_link_passes(self):
        self.assertEqual(self.run_check({"a.md": "[b](sub/b.md)", "sub/b.md": "x"}), [])

    def test_missing_target_is_reported_with_line_number(self):
        problems = self.run_check({"a.md": "ok\n\n[gone](nope.md)"})
        self.assertEqual(len(problems), 1)
        self.assertIn(":3:", problems[0])
        self.assertIn("nope.md", problems[0])

    def test_fragment_is_stripped_but_file_must_exist(self):
        self.assertEqual(self.run_check({"a.md": "[x](b.md#sec)", "b.md": "# sec"}), [])
        self.assertEqual(len(self.run_check({"a.md": "[x](c.md#sec)"})), 1)

    def test_urls_mailto_and_pure_fragments_are_skipped(self):
        text = "[a](https://example.com/x) [b](mailto:a@b.c) [c](#top) [d](http://x/y.md)"
        self.assertEqual(self.run_check({"a.md": text}), [])

    def test_links_in_code_fences_and_inline_code_are_ignored(self):
        text = "```\n[x](missing.md)\n```\n`[y](missing2.md)` and ~~~\n"
        self.assertEqual(self.run_check({"a.md": text}), [])

    def test_titles_angle_brackets_and_images(self):
        text = '[t](b.md "title") [u](<b.md>) ![i](img/none.png)'
        problems = self.run_check({"a.md": text, "b.md": "x"})
        self.assertEqual(len(problems), 1)
        self.assertIn("img/none.png", problems[0])

    def test_root_relative_links_resolve_against_repo_root(self):
        self.assertEqual(self.run_check({"docs/a.md": "[x](/top.md)", "top.md": "x"}), [])

    def test_directories_are_valid_targets(self):
        self.assertEqual(self.run_check({"a.md": "[d](dir/)", "dir/x.txt": "x"}), [])


if __name__ == "__main__":
    unittest.main()
