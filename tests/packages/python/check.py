"""Reads the message that the C# program wrote, and writes it again."""

import sys
from pathlib import Path

from ground_station_icd.navigation.v1 import navigation_pb2

content = Path(sys.argv[1]).read_bytes()
report = navigation_pb2.PositionReport.FromString(content)
assert (report.position.latitude, report.position.longitude) == (32.5, -34.75)
assert report.speed == 12.5
assert report.mode == navigation_pb2.NAVIGATION_MODE_GPS
assert report.SerializeToString(deterministic=True) == content
print("OK: Python reads the message of the C# program")
