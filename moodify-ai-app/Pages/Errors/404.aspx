<%@ Page Title="Sayfa Bulunamadı" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" %>
<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main class="text-center py-5" style="min-height: 60vh; display: flex; flex-direction: column; justify-content: center; align-items: center;">
        <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 80px;">sentiment_dissatisfied</span>
        <h1 class="display-1 fw-bold" style="color: var(--text-primary);">404</h1>
        <h2 class="h3 mb-4" style="color: var(--text-muted);">Aradığınız sayfa bulunamadı.</h2>
        <p class="mb-4 text-muted">Yanlış bir notaya basmış olabilirsiniz. Anasayfaya dönüp müziğe devam edelim.</p>
        <a href="/" class="btn-primary-spotify text-decoration-none px-4 py-2 d-inline-block" style="border-radius: 50px; font-weight: bold; color: black !important;">Anasayfaya Dön</a>
    </main>
</asp:Content>
