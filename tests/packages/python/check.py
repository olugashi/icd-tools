"""Reads the message that the C# program wrote, and writes it again."""

import sys
from pathlib import Path

from town_bakery_icd.oven.v1 import oven_pb2

content = Path(sys.argv[1]).read_bytes()
report = oven_pb2.OvenReading.FromString(content)
assert (report.dough.core, report.dough.weight) == (32.5, -34.75)
assert report.temperature == 12.5
assert report.mode == oven_pb2.OVEN_MODE_BAKE
assert report.SerializeToString(deterministic=True) == content
print("OK: Python reads the message of the C# program")
