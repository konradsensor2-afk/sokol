// Przepisuje ikonę, wersję i manifest z biblioteki do programu startowego: zasoby program.exe program.dll
using var u = new Microsoft.NET.HostModel.ResourceUpdater(args[0]);
u.AddResourcesFromPEImage(args[1]).Update();
