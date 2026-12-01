using System.Text;

namespace CineGloss.Core.Translation.Running;

public static class IdMarkers
{
    public static int CountNew(StringBuilder text, int previousLength)
    {
        const string marker = "\"id\":";
        var start = Math.Max(0, previousLength - marker.Length + 1);
        var count = 0;
        var limit = text.Length - marker.Length;
        for (var i = start; i <= limit; i++)
        {
            var matched = true;
            for (var j = 0; j < marker.Length; j++)
            {
                if (text[i + j] != marker[j])
                {
                    matched = false;
                    break;
                }
            }
            if (matched)
            {
                count++;
                i += marker.Length - 1;
            }
        }
        return count;
    }
}
