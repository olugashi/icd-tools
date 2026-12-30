using System.IO;
using Google.Protobuf;
using GroundStation.Icd.Common.V1;
using GroundStation.Icd.Navigation.V1;

// Writes a message to the file in the first argument.
var report = new PositionReport
{
    Position = new Position { Latitude = 32.5, Longitude = -34.75 },
    Speed = 12.5,
    Mode = NavigationMode.Gps,
};
File.WriteAllBytes(args[0], report.ToByteArray());
