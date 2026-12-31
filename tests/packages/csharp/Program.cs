using System.IO;
using Google.Protobuf;
using TownBakery.Common.V1;
using TownBakery.Oven.V1;

// Writes a message to the file in the first argument.
var report = new OvenReading
{
    Dough = new Dough { Core = 32.5, Weight = -34.75 },
    Temperature = 12.5,
    Mode = OvenMode.Bake,
};
File.WriteAllBytes(args[0], report.ToByteArray());
