namespace CineGloss.App.Windows.Controls;

/// <summary>
/// Line icons on a 24 grid (UX-VIS-23), drawn in the Lucide style for this app. Markup is a small SVG subset
/// (path, circle, ellipse, rect, g) read by <see cref="IconView"/>; <c>class</c> names the parts an icon animates.
/// </summary>
internal static class IconData
{
    public static readonly IReadOnlyDictionary<string, string> Markup = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["play"] = """<path d="M7 4.6v14.8a1 1 0 0 0 1.53.85l11.6-7.4a1 1 0 0 0 0-1.7L8.53 3.75A1 1 0 0 0 7 4.6z" fill="1" stroke="0"/>""",
        ["pause"] = """<rect x="6" y="4" width="4.2" height="16" rx="1.2" fill="1" stroke="0"/><rect x="13.8" y="4" width="4.2" height="16" rx="1.2" fill="1" stroke="0"/>""",
        ["search"] = """<circle cx="11" cy="11" r="7"/><path d="M20 20l-3.6-3.6"/>""",
        ["sliders"] = """<path d="M4 7h16M4 12h16M4 17h16" opacity=".5"/><circle class="k1" cx="15" cy="7" r="2.3" fill="1"/><circle class="k2" cx="9" cy="12" r="2.3" fill="1"/><circle class="k3" cx="16" cy="17" r="2.3" fill="1"/>""",
        ["info"] = """<circle cx="12" cy="12" r="9"/><path d="M12 11v5M12 8h.01"/>""",
        ["chevR"] = """<path d="M9 6l6 6-6 6"/>""",
        ["chevL"] = """<path d="M15 6l-6 6 6 6"/>""",
        ["chevD"] = """<path d="M6 9l6 6 6-6"/>""",
        ["chevU"] = """<path d="M6 15l6-6 6 6"/>""",
        ["skipB"] = """<path d="M18 19L9 12l9-7v14z" fill="1"/><path d="M6 5v14"/>""",
        ["skipF"] = """<path d="M6 5l9 7-9 7V5z" fill="1"/><path d="M18 5v14"/>""",
        ["vol"] = """<path d="M11 5L6.5 9H3v6h3.5L11 19V5z"/><path d="M15.5 9a4 4 0 0 1 0 6M18.5 6a8 8 0 0 1 0 12"/>""",
        ["volOff"] = """<path d="M11 5L6.5 9H3v6h3.5L11 19V5z"/><path d="M16 9.5l5 5M21 9.5l-5 5"/>""",
        ["captions"] = """<rect x="3" y="5" width="18" height="14" rx="3"/><path d="M7 15h4M14 15h3M7 11h2M12 11h5"/>""",
        ["panel"] = """<rect x="3" y="4" width="18" height="16" rx="3"/><path d="M15 4v16"/>""",
        ["full"] = """<path d="M8 3H5a2 2 0 0 0-2 2v3M21 8V5a2 2 0 0 0-2-2h-3M3 16v3a2 2 0 0 0 2 2h3M16 21h3a2 2 0 0 0 2-2v-3"/>""",
        ["fullExit"] = """<path d="M8 3v3a2 2 0 0 1-2 2H3M21 8h-3a2 2 0 0 1-2-2V3M3 16h3a2 2 0 0 1 2 2v3M16 21v-3a2 2 0 0 1 2-2h3"/>""",
        ["x"] = """<path d="M6 6l12 12M18 6L6 18"/>""",
        ["minus"] = """<path d="M5 12h14"/>""",
        ["plus"] = """<path d="M12 5v14M5 12h14"/>""",
        ["rotate"] = """<path d="M3 12a9 9 0 1 0 3-6.7L3 8"/><path d="M3 3v5h5"/>""",
        ["retry"] = """<path d="M21 12a9 9 0 1 1-3-6.7L21 8"/><path d="M21 3v5h-5"/>""",
        ["lock"] = """<rect x="5" y="11" width="14" height="10" rx="2"/><path d="M8 11V7a4 4 0 0 1 8 0v4"/>""",
        ["more"] = """<circle cx="5" cy="12" r="1.3" fill="1"/><circle cx="12" cy="12" r="1.3" fill="1"/><circle cx="19" cy="12" r="1.3" fill="1"/>""",
        ["code"] = """<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5M10 13l-2 2 2 2M14 13l2 2-2 2"/>""",
        ["file"] = """<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8z"/><path d="M14 3v5h5"/><path d="M10 12v5l4-2.5z" fill="1"/>""",
        ["check"] = """<path d="M5 12l5 5 9-10"/>""",
        ["trash"] = """<path d="M4 7h16M10 11v6M14 11v6M6 7l1 12a2 2 0 0 0 2 2h6a2 2 0 0 0 2-2l1-12M9 7V5a1 1 0 0 1 1-1h4a1 1 0 0 1 1 1v2"/>""",
        ["star"] = """<path d="M12 3.5l2.6 5.3 5.8.8-4.2 4.1 1 5.8-5.2-2.7-5.2 2.7 1-5.8-4.2-4.1 5.8-.8z" fill="1" stroke="0"/>""",
        ["alert"] = """<circle cx="12" cy="12" r="9"/><path d="M12 7.5v5.5M12 16.5h.01"/>""",
        ["external"] = """<path d="M14 4h6v6M20 4l-9 9M18 14v4a2 2 0 0 1-2 2H6a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h4"/>""",
        ["pencil"] = """<path d="M15 5l4 4M4 20l1-5L16 4a2.1 2.1 0 0 1 3 0l1 1a2.1 2.1 0 0 1 0 3L9 19z"/>""",
        ["keyboard"] = """<rect x="2.5" y="6" width="19" height="12" rx="2.5"/><path d="M6.5 10h.01M10 10h.01M14 10h.01M17.5 10h.01M8 14h8"/>""",
        ["folder"] = """<g class="fd"><path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/></g>""",
        ["folderPlus"] = """<path d="M3 7a2 2 0 0 1 2-2h4l2 2h8a2 2 0 0 1 2 2v8a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2z"/><path d="M12 10v6M9 13h6"/>""",
        ["globe"] = """<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3a14 14 0 0 1 0 18M12 3a14 14 0 0 0 0 18"/>""",
        ["book"] = """<g class="bk"><path d="M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2z"/><path d="M4 21V5"/></g>""",
        ["gamepad"] = """<g class="pad"><rect x="2" y="7" width="20" height="11" rx="5"/><path d="M7 11v3M5.5 12.5h3M15 12h.01M18 13h.01"/></g>""",
        ["sparkle"] = """<g class="spk"><path d="M12 3v4M12 17v4M3 12h4M17 12h4M6 6l2.5 2.5M15.5 15.5L18 18M6 18l2.5-2.5M15.5 8.5L18 6"/></g>""",
        ["film"] = """<rect x="3" y="3" width="18" height="18" rx="2"/><path d="M7 3v18M17 3v18"/><g class="sp"><path d="M3 8h4M3 16h4M17 8h4M17 16h4"/></g>""",
        ["cc"] = """<rect x="3" y="5" width="18" height="14" rx="3"/><path class="c1" d="M10 10.5a2 2 0 1 0 0 3"/><path class="c2" d="M17 10.5a2 2 0 1 0 0 3"/>""",
        ["db"] = """<ellipse class="lid" cx="12" cy="6" rx="8" ry="3"/><path d="M4 6v12c0 1.7 3.6 3 8 3s8-1.3 8-3V6M4 12c0 1.7 3.6 3 8 3s8-1.3 8-3"/>""",
        ["about"] = """<circle cx="12" cy="12" r="9"/><path d="M12 16v-4"/><path class="idot" d="M12 8h.01"/>""",
        ["languages"] = """<path d="M4 5h9M8.5 3v2M11 5c-.8 4-3.5 7-7 8.5M6.5 9c1 2 3 3.6 5.5 4.5"/><path d="M13 21l4-9 4 9M14.5 18h5"/>""",
        ["list"] = """<path d="M9 6h11M9 12h11M9 18h11"/><circle cx="4.5" cy="6" r="1" fill="1"/><circle cx="4.5" cy="12" r="1" fill="1"/><circle cx="4.5" cy="18" r="1" fill="1"/>""",
        ["cols"] = """<rect x="3" y="4" width="18" height="16" rx="2.5"/><path d="M12 4v16"/>""",
        ["shield"] = """<path d="M12 3 5 6v5c0 4.5 3 8.3 7 10 4-1.7 7-5.5 7-10V6z"/>""",
        ["copy"] = """<rect x="8" y="8" width="12" height="12" rx="2"/><path d="M16 8V6a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v8a2 2 0 0 0 2 2h2"/>""",
        ["send"] = """<path d="M4 12 20 4l-6 16-3-7z"/>""",
        ["down"] = """<path d="M12 4v13M6 11l6 6 6-6M5 20h14"/>""",
    };
}
