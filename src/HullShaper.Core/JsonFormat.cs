using Newtonsoft.Json;
using Newtonsoft.Json.Serialization;

namespace HullShaper.Core;

internal static class JsonFormat
{
    public static JsonSerializerSettings Settings { get; } = new()
    {
        ContractResolver = new DefaultContractResolver { NamingStrategy = new CamelCaseNamingStrategy { ProcessDictionaryKeys = false } },
        NullValueHandling = NullValueHandling.Ignore,
    };
}
