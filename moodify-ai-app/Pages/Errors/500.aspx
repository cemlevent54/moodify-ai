<%@ Page Title="Sunucu Hatası" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" %>
<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main class="text-center py-5" style="min-height: 60vh; display: flex; flex-direction: column; justify-content: center; align-items: center;">
        <span class="material-symbols-rounded text-danger mb-3" style="font-size: 80px;">error</span>
        <h1 class="display-1 fw-bold" style="color: var(--text-primary);">500</h1>
        <h2 class="h3 mb-4" style="color: var(--text-muted);">Beklenmeyen bir hata oluştu.</h2>
        <p class="mb-4 text-muted">Sistemlerimizde geçici bir sorun yaşıyoruz. Lütfen daha sonra tekrar deneyin.</p>
        <a href="/" class="btn-primary-spotify text-decoration-none px-4 py-2 d-inline-block" style="border-radius: 50px; font-weight: bold; color: black !important;">Anasayfaya Dön</a>
    </main>
</asp:Content>
