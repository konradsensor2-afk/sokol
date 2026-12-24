using System.Collections.Generic;

namespace Sokol;

public record SyncAsk(string Name, string Origin, string[] Urls, Cursor Store, Cursor Members, List<string> PushStore, List<string> PushMembers);
