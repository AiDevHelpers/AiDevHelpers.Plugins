using AiDevHelpers.Plugins;

namespace Fixture.Contracts;

public interface INotes
{
    string Read(string id);

    [DangerousOperation(DangerLevel.High)]
    bool Delete(string id, ApprovalTicket ticket);

    [DangerousOperation(DangerLevel.High)]
    int DeleteMany(IList<string> ids, ApprovalTicket ticket);

    int Count();
}
