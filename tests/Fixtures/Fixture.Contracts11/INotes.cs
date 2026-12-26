using AiDevHelpers.Plugins;

namespace Fixture.Contracts;

public interface INotes
{
    string Read(string id);

    [DangerousOperation(DangerLevel.High)]
    bool Delete(string id, ApprovalTicket ticket);

    int Count();
}
