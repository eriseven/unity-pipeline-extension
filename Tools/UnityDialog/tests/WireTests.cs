using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Upe.Dialogs;
using Xunit;

namespace Upe.Tests;

public class WireTests
{
    [Fact]
    public void LegacyBytes()
    {
        var d = new Dialog("1:2", "0", "中😀", "<&'\n", [new("b0", "取消", true)], true);
        var provider = new GuardTests.Fake { Items = [d] };
        var target = new Target(41, 50);
        var token = new Controller(provider, "", () => 1234).Snapshot(target).Single().DialogId;
        const string input = """{"Identity":"1:2","Owner":"0","Title":"\u4E2D\uD83D\uDE00","Message":"\u003C\u0026\u0027\n","Buttons":[{"ButtonId":"b0","Label":"\u53D6\u6D88","Enabled":true,"Risk":"normal"}]}""";
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(input)));
        Assert.Equal(hash, Controller.Fingerprint(d));
        Assert.Equal("""{"Target":{"Pid":41,"Started":50},"Time":1234,"Fingerprint":""" + "\"" + hash + "\"}",
            Encoding.UTF8.GetString(Convert.FromHexString(token)));
        const string web = """{"schemaVersion":1,"status":"ok","backend":"windows-uia","coverage":"recognized-native-dialogs","dialogs":[{"title":"\u4E2D\uD83D\uDE00","message":"\u003C\u0026\u0027\n","buttons":[{"buttonId":"b0","label":"\u53D6\u6D88","enabled":true,"risk":"normal"}],"topmost":true,"kind":"native-message","dialogId":""}],"target":{"pid":41,"session":"50"}}""";
        var legacy = new { schemaVersion = 1, status = "ok", backend = "windows-uia",
            coverage = "recognized-native-dialogs", dialogs = new[]{d}, target = new { pid = 41, session = "50" } };
        Assert.Equal(web, JsonSerializer.Serialize(legacy, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
        Assert.Equal(web, JsonSerializer.Serialize(new ListResponse(1, "ok", "windows-uia",
            "recognized-native-dialogs", [d], new(41, "50")), WebJson.Default.ListResponse));
        Assert.Equal("""{"schemaVersion":1,"status":"error","code":"UNKNOWN_OUTCOME","dispatched":null,"verified":false}""",
            JsonSerializer.Serialize(new ErrorResponse(1, "error", "UNKNOWN_OUTCOME", null, false), WebJson.Default.ErrorResponse));
    }
}
