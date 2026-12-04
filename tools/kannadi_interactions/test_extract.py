import os
from pathlib import Path
from tempfile import TemporaryDirectory
import unittest
from unittest.mock import patch

import numpy as np

from extract import extract


class PoseReuseTest(unittest.TestCase):
    def test_reuses_unchanged_source_and_reads_a_same_size_edit(self):
        run = "20261125_131654"
        with TemporaryDirectory() as directory:
            root = Path(directory)
            source = root / f"{run}_Kannadi_VR1_.csv"
            original = "monotonicTime,GameObjectPosX,GameObjectPosZ\n0,1,2\n"
            source.write_text(original)
            cache = root / "shared"
            first = root / "first"
            self.assertFalse(extract(source, first, run, pose_cache=cache))

            second = root / "second"
            with patch("extract.csv.read_csv", side_effect=AssertionError("Pose CSV was read again")):
                self.assertTrue(extract(source, second, run, pose_cache=cache))
            relative = Path(run) / (source.stem + ".npz")
            self.assertEqual((first / relative).read_bytes(), (second / relative).read_bytes())

            info = source.stat()
            source.write_text(original.replace("0,1,2", "0,9,2"))
            os.utime(source, ns=(info.st_atime_ns, info.st_mtime_ns))
            third = root / "third"
            self.assertFalse(extract(source, third, run, pose_cache=cache))
            with np.load(third / relative, allow_pickle=False) as data:
                self.assertEqual(data["GameObjectPosX"].tolist(), [9])


if __name__ == "__main__":
    unittest.main()
