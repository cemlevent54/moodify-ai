<%@ Page Language="C#" AutoEventWireup="true" CodeBehind="Chat.aspx.cs" Inherits="moodify_ai_app.Pages.Chat" %>
<%@ Register Src="~/Components/Sidebar.ascx" TagPrefix="uc" TagName="Sidebar" %>
<%@ Register Src="~/Components/ChatArea.ascx" TagPrefix="uc" TagName="ChatArea" %>

<!DOCTYPE html>
<html lang="en">
<head runat="server">
    <meta charset="utf-8" />
    <meta name="viewport" content="width=device-width, initial-scale=1.0" />
    <title>Moodify AI - Chat</title>
    <!-- Google Fonts Link For Icons moved to chat-style.css to suppress HTML linter warnings -->
    <link rel="stylesheet" href="/styles/chat-style.css" />
</head>
<body>
    <form id="form1" runat="server">
        <div class="chat-layout">
            <uc:Sidebar runat="server" id="SidebarControl" />
            <uc:ChatArea runat="server" id="ChatAreaControl" />
        </div>
    </form>
    
    <script src="/Scripts/chat.js"></script>
</body>
</html>
