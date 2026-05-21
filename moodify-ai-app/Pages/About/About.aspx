<%@ Page Title="About" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="About.aspx.cs" Inherits="moodify_ai_app.About" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main aria-labelledby="title" class="py-5">
        <h1 id="title" class="display-5 fw-bold mb-4 text-center" style="color: var(--text-primary);">Hakkımızda</h1>
        
        <div class="row justify-content-center">
            <div class="col-md-8">
                <div class="p-4 mb-4" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <h2 class="h4 mb-3 text-primary-spotify">Moodify AI Nedir?</h2>
                    <p class="text-muted" style="line-height: 1.8;">
                        Moodify AI, anlık ruh halinize ve hislerinize en uygun müzikleri bulmanızı sağlayan yapay zeka destekli bir platformdur. Klasik tür bazlı aramaların ötesine geçerek, hislerinizi ifade ettiğiniz cümleleri analiz eder ve Spotify entegrasyonu sayesinde saniyeler içinde size özel çalma listeleri oluşturur.
                    </p>
                </div>
                
                <div class="p-4" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <h2 class="h4 mb-3 text-warning">Yasal Uyarı ve Limitler (Disclaimer)</h2>
                    <p class="text-muted" style="line-height: 1.8;">
                        <strong>Yapay Zeka Sınırları:</strong> Moodify AI, önerilerini sağlamak için gelişmiş dil modelleri (LLM) kullanır. Ancak yapay zeka bazen beklenmedik veya ruh halinize tam uymayan şarkılar önerebilir. Listeyi kaydetmeden önce şarkıları gözden geçirmeniz tavsiye edilir.
                        <br /><br />
                        <strong>Spotify Kullanımı:</strong> Çalma listelerini kaydedebilmek için Spotify hesabınıza yetki vermeniz gerekmektedir. Moodify AI sadece çalma listesi oluşturma yetkisi ister; parolanıza veya diğer özel verilerinize erişmez. API limitleri dahilinde günlük kullanım sınırları uygulanabilir.
                    </p>
                </div>
            </div>
        </div>
    </main>
</asp:Content>
