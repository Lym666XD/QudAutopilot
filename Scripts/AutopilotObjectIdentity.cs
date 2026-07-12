using XRL.World;

namespace QudAutopilot
{
    /// <summary>
    /// Read-only object identity helpers. GameObject.ID is intentionally forbidden here:
    /// its getter assigns a persistent BaseID when the object has none.
    /// </summary>
    internal static class AutopilotObjectIdentity
    {
        public static string GetExistingId(GameObject obj)
        {
            try
            {
                return obj == null ? null : obj.IDIfAssigned;
            }
            catch
            {
                return null;
            }
        }
    }
}
