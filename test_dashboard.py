"""Exercise the optional launcher without requiring a physical keyboard."""
import unittest
from unittest.mock import patch
import main


class DashboardTests(unittest.TestCase):
    @patch("main.sys.argv", ["main.py", "--dashboard"])
    @patch("main.subprocess.Popen")
    def test_dashboard_only(self, launch):
        with patch("main.Path.is_file", return_value=True):
            main.main()
        path = main._project_dir() / "dashboard" / "ApexOLED.exe"
        launch.assert_called_once_with([str(path)], cwd=path.parent)

    @patch("main.sys.argv", ["main.py", "--dashboard"])
    @patch("main.subprocess.Popen")
    def test_missing_build(self, launch):
        with patch("main.Path.is_file", return_value=False):
            with self.assertRaisesRegex(SystemExit, "build.ps1"):
                main.main()
        launch.assert_not_called()


if __name__ == "__main__":
    unittest.main()
