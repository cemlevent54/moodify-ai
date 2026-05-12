<%@ Page Title="Giriş Yap" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="moodify_ai_app.Pages.Auth.Login" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="row justify-content-center mt-5">
        <div class="col-md-4">
            <div id="registrationSuccessAlert" class="alert alert-success d-none mb-4 shadow-sm" role="alert">
                <i class="bi bi-check-circle-fill me-2"></i>Kayıt işleminiz başarılı! Şimdi giriş yapabilirsiniz.
            </div>

            <div class="card shadow-lg border-0 rounded-3">
                <div class="card-body p-4">
                    <h3 class="card-title text-center mb-4 fw-bold">Hoş Geldiniz</h3>
                    <p class="text-muted text-center mb-4">Moodify AI ile duygularınızı yönetmeye başlayın.</p>
                    
                    <div class="mb-3">
                        <label for="txtUsername" class="form-label">Kullanıcı Adı veya E-posta</label>
                        <input type="text" class="form-control" id="txtUsername" placeholder="Kullanıcı adınızı girin" required />
                    </div>
                    
                    <div class="mb-4">
                        <label for="txtPassword" class="form-label">Şifre</label>
                        <input type="password" class="form-control" id="txtPassword" placeholder="Şifrenizi girin" required />
                    </div>
                    
                    <div class="d-grid mb-3">
                        <button type="button" class="btn btn-primary btn-lg shadow-sm" onclick="login()">Giriş Yap</button>
                    </div>

                    <div class="text-center">
                        <p class="mb-0">Hesabınız yok mu? <a href="/register" class="text-decoration-none">Kayıt Ol</a></p>
                    </div>
                </div>
            </div>
        </div>
    </div>

    <!-- Error Modal -->
    <div class="modal fade" id="errorModal" tabindex="-1" aria-labelledby="errorModalLabel" aria-hidden="true">
        <div class="modal-dialog modal-dialog-centered">
            <div class="modal-content border-0 shadow">
                <div class="modal-header bg-danger text-white border-0">
                    <h5 class="modal-title" id="errorModalLabel"><i class="bi bi-exclamation-triangle-fill me-2"></i>Giriş Başarısız</h5>
                    <button type="button" class="btn-close btn-close-white" data-bs-dismiss="modal" aria-label="Close"></button>
                </div>
                <div class="modal-body p-4">
                    <p id="modalErrorMessage" class="mb-0 text-dark"></p>
                </div>
                <div class="modal-footer border-0">
                    <button type="button" class="btn btn-secondary" data-bs-dismiss="modal">Kapat</button>
                </div>
            </div>
        </div>
    </div>

    <script>
        document.addEventListener("DOMContentLoaded", function() {
            const urlParams = new URLSearchParams(window.location.search);
            if (urlParams.get('registered') === 'true') {
                document.getElementById("registrationSuccessAlert").classList.remove("d-none");
            }
        });

        function login() {
            const username = document.getElementById("txtUsername").value;
            const password = document.getElementById("txtPassword").value;

            if (!username || !password) {
                showError("Lütfen kullanıcı adı ve şifre girin.");
                return;
            }

            fetch('/api/auth/login', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({ Username: username, Password: password })
            })
            .then(response => response.json())
            .then(data => {
                if (data.success) {
                    // Verileri tek bir JSON objesi olarak sakla
                    const authData = {
                        accessToken: data.data.accessToken,
                        refreshToken: data.data.refreshToken,
                        userId: data.data.userId,
                        username: data.data.username
                    };
                    localStorage.setItem("moodify_auth", JSON.stringify(authData));

                    // Sohbet sayfasına yönlendir
                    window.location.href = "/chat";
                } else {
                    showError(data.message || "Giriş yapılamadı.");
                }
            })
            .catch(error => {
                console.error("API Hatası:", error);
                showError("Sunucu ile bağlantı kurulamadı.");
            });
        }

        function showError(message) {
            document.getElementById("modalErrorMessage").innerText = message;
            const errorModal = new bootstrap.Modal(document.getElementById('errorModal'));
            errorModal.show();
        }
    </script>
</asp:Content>
