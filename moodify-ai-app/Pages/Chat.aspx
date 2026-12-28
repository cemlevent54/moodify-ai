<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Chat.aspx.cs" Inherits="moodify_ai_app.Pages.Chat" %>
<%@ Register Src="~/Components/Sidebar.ascx" TagPrefix="uc" TagName="Sidebar" %>
<%@ Register Src="~/Components/ChatArea.ascx" TagPrefix="uc" TagName="ChatArea" %>
<%@ Register Src="~/Components/PlaylistPanel.ascx" TagPrefix="uc" TagName="PlaylistPanel" %>

<!DOCTYPE html>
<html lang="en"<%= moodify_ai_app.Infrastructure.DemoMode.HtmlAttribute %>>
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>Moodify AI - Chat</title>
    <asp:PlaceHolder runat="server"><%= moodify_ai_app.Infrastructure.DemoMode.HeadHtml %></asp:PlaceHolder>
    <link rel="stylesheet" href="/styles/chat-style.css" />
    <link rel="stylesheet" href="/styles/playlist-panel.css?v=20261228" />
</head>
<body>
    <form id="form1" runat="server">
        <div class="chat-layout">
            <uc:Sidebar runat="server" id="SidebarControl" />
            <uc:ChatArea runat="server" id="ChatAreaControl" />
            <uc:PlaylistPanel runat="server" id="PlaylistPanelControl" />
        </div>
    </form>

    <script src="/Scripts/moodify-ui.js?v=20260541"></script>
    <script src="/Scripts/chat.js?v=20261228"></script>
    <script src="/Scripts/playlist-panel.js?v=20260545"></script>
    <script src="/Scripts/social-card.js?v=20261228"></script>
</body>
</html>
