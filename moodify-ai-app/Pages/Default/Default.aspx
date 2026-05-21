<%@ Page Title="Home Page" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Default.aspx.cs" Inherits="moodify_ai_app._Default" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main class="text-center py-5">
        <!-- Hero Section -->
        <section class="row justify-content-center mb-5" aria-labelledby="heroTitle">
            <div class="col-md-8">
                <h1 id="heroTitle" class="display-4 fw-bold mb-3" style="color: var(--text-primary);">Duygularınızı <span class="text-primary-spotify">Müziğe</span> Dönüştürün</h1>
                <p class="lead text-muted mb-4">Moodify AI, ruh halinizi analiz ederek size en uygun Spotify çalma listelerini saniyeler içinde oluşturur.</p>
                <div class="d-flex justify-content-center gap-3 flex-column flex-sm-row">
                    <a href="/register" class="btn-primary-spotify">Hemen Başla</a>
                    <a href="/chat" class="btn-secondary-spotify">Yapay Zeka ile Sohbet Et</a>
                </div>
            </div>
        </section>

        <!-- Features Section -->
        <section class="row mt-5" aria-labelledby="featuresTitle">
            <h2 id="featuresTitle" class="visually-hidden">Özellikler</h2>
            <div class="col-md-4 mb-4">
                <div class="card h-100 border-0 p-4 text-start" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 48px;">sentiment_satisfied</span>
                    <h3 class="h5 fw-bold" style="color: var(--text-primary);">Duygudan Öneriye</h3>
                    <p class="text-muted">Nasıl hissettiğinizi yapay zekaya anlatın, o sizin için en uygun müzikleri bulsun.</p>
                </div>
            </div>
            <div class="col-md-4 mb-4">
                <div class="card h-100 border-0 p-4 text-start" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 48px;">queue_music</span>
                    <h3 class="h5 fw-bold" style="color: var(--text-primary);">Anında Spotify'a Aktar</h3>
                    <p class="text-muted">Beğendiğiniz listeyi tek tıkla doğrudan Spotify hesabınıza kaydedin.</p>
                </div>
            </div>
            <div class="col-md-4 mb-4">
                <div class="card h-100 border-0 p-4 text-start" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <span class="material-symbols-rounded text-primary-spotify mb-3" style="font-size: 48px;">history</span>
                    <h3 class="h5 fw-bold" style="color: var(--text-primary);">Sohbet Geçmişi</h3>
                    <p class="text-muted">Tüm geçmiş konuşmalarınız ve taslak listeleriniz hesabınızda güvenle saklanır.</p>
                </div>
            </div>
        </section>

        <!-- How It Works Section -->
        <section class="row mt-5 mb-5 py-5" style="background-color: var(--bg-elevated); border-radius: 24px;" aria-labelledby="howItWorksTitle">
            <div class="col-12 text-center mb-4">
                <h2 id="howItWorksTitle" class="fw-bold" style="color: var(--text-primary);">Nasıl Çalışır?</h2>
            </div>
            <div class="col-md-4 text-center mb-4 mb-md-0">
                <div class="rounded-circle bg-dark text-primary-spotify d-flex align-items-center justify-content-center mx-auto mb-3" style="width: 60px; height: 60px; font-size: 24px; font-weight: bold; border: 2px solid var(--primary-color);">1</div>
                <h4 class="h5" style="color: var(--text-primary);">Giriş Yapın</h4>
                <p class="text-muted small px-3">Hesap oluşturun ve Spotify hesabınızı güvenle bağlayın.</p>
            </div>
            <div class="col-md-4 text-center mb-4 mb-md-0">
                <div class="rounded-circle bg-dark text-primary-spotify d-flex align-items-center justify-content-center mx-auto mb-3" style="width: 60px; height: 60px; font-size: 24px; font-weight: bold; border: 2px solid var(--primary-color);">2</div>
                <h4 class="h5" style="color: var(--text-primary);">Hislerinizi Anlatın</h4>
                <p class="text-muted small px-3">Yapay zekaya bugünkü modunuzdan, ne dinlemek istediğinizden bahsedin.</p>
            </div>
            <div class="col-md-4 text-center">
                <div class="rounded-circle bg-dark text-primary-spotify d-flex align-items-center justify-content-center mx-auto mb-3" style="width: 60px; height: 60px; font-size: 24px; font-weight: bold; border: 2px solid var(--primary-color);">3</div>
                <h4 class="h5" style="color: var(--text-primary);">Listenizi Dinleyin</h4>
                <p class="text-muted small px-3">Önerilen çalma listesini saniyeler içinde Spotify'da dinlemeye başlayın.</p>
            </div>
        </section>
    </main>
</asp:Content>
