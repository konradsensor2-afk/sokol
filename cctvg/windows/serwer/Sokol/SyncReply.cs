using System.Collections.Generic;

namespace Sokol;

public record SyncReply(string Name, string Origin, string Url, bool LanOpen, Ledger.Page Store, Ledger.Page Members, List<string> Missing);
