using System;
#if !NET48
using System.Text.Json;
#endif

namespace DshStarter.Core
{
    public static class JsonCompat
    {
#if NET48
        private static readonly System.Web.Script.Serialization.JavaScriptSerializer Serializer =
            new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = 32 * 1024 * 1024 };

        public static string Serialize(object value, bool indented)
        {
            return Serializer.Serialize(value);
        }

        public static T Deserialize<T>(string json)
        {
            return Serializer.Deserialize<T>(json);
        }
#else
        private static readonly JsonSerializerOptions IndentedOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true
        };

        private static readonly JsonSerializerOptions CompactOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true
        };

        public static string Serialize(object value, bool indented)
        {
            if (value == null) return "null";
            return JsonSerializer.Serialize(value, value.GetType(), indented ? IndentedOptions : CompactOptions);
        }

        public static T Deserialize<T>(string json)
        {
            return JsonSerializer.Deserialize<T>(json, CompactOptions);
        }
#endif
    }
}
