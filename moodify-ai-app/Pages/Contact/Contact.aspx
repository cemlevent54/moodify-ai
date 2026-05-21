<%@ Page Title="Contact" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Contact.aspx.cs" Inherits="moodify_ai_app.Contact" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <main aria-labelledby="title" class="py-5">
        <h1 id="title" class="display-5 fw-bold mb-4 text-center" style="color: var(--text-primary);">İletişim</h1>
        
        <div class="row justify-content-center">
            <div class="col-md-6">
                <div class="p-4 h-100" style="background-color: var(--bg-surface); border-radius: 16px;">
                    <h2 class="h5 mb-4 text-primary-spotify">Bize Ulaşın</h2>
                    <p class="text-muted mb-4">Moodify AI hakkında sorularınız, geri bildirimleriniz veya teknik destek talepleriniz için aşağıdaki iletişim kanallarını kullanabilirsiniz.</p>
                    
                    <ul class="list-unstyled">
                        <li class="mb-3 d-flex align-items-center">
                            <span class="material-symbols-rounded text-primary-spotify me-3">mail</span>
                            <div>
                                <strong>Destek:</strong><br />
                                <a href="mailto:support@moodify-ai.com" class="text-decoration-none text-muted">support@moodify-ai.com</a>
                            </div>
                        </li>
                        <li class="mb-3 d-flex align-items-center">
                            <span class="material-symbols-rounded text-primary-spotify me-3">campaign</span>
                            <div>
                                <strong>İşbirlikleri:</strong><br />
                                <a href="mailto:hello@moodify-ai.com" class="text-decoration-none text-muted">hello@moodify-ai.com</a>
                            </div>
                        </li>
                    </ul>
                </div>
            </div>
        </div>
    </main>
</asp:Content>
