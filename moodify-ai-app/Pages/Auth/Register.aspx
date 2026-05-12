<%@ Page Title="Kayıt Ol" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Register.aspx.cs" Inherits="moodify_ai_app.Pages.Auth.Register" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="row justify-content-center mt-5">
        <div class="col-md-5">
            <div class="card shadow-lg border-0 rounded-3">
                <div class="card-body p-4">
                    <h3 class="card-title text-center mb-4 fw-bold">Yeni Hesap Oluştur</h3>
                    <p class="text-muted text-center mb-4">Moodify AI'ya katılın ve ruh halinizi keşfedin.</p>
                    
                    <div class="mb-3">
                        <label for="txtUsername" class="form-label">Kullanıcı Adı</label>
                        <input type="text" class="form-control" id="txtUsername" placeholder="Kullanıcı adınızı seçin" required />
                    </div>

                    <div class="mb-3">
                        <label for="txtFullName" class="form-label">Ad Soyad</label>
                        <input type="text" class="form-control" id="txtFullName" placeholder="Tam adınızı girin" required />
                    </div>

                    <div class="mb-3">
                        <label for="txtEmail" class="form-label">E-posta Adresi</label>
                        <input type="email" class="form-control" id="txtEmail" placeholder="ornek@email.com" required />
                    </div>
                    
                    <div class="mb-4">
                        <label for="txtPassword" class="form-label">Şifre</label>
                        <input type="password" class="form-control" id="txtPassword" placeholder="Güçlü bir şifre belirleyin" required />
                    </div>
                    
                    <div class="d-grid mb-3">
                        <button type="button" class="btn btn-primary btn-lg shadow-sm" onclick="register()">Kayıt Ol</button>
                    </div>

                    <div class="text-center">
                        <p class="mb-0">Zaten hesabınız var mı? <a href="/login" class="text-decoration-none">Giriş Yap</a></p>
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
                    <h5 class="modal-title" id="errorModalLabel"><i class="bi bi-exclamation-triangle-fill me-2"></i>Kayıt Başarısız</h5>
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
        function register() {
            const username = document.getElementById("txtUsername").value;
            const fullName = document.getElementById("txtFullName").value;
            const email = document.getElementById("txtEmail").value;
            const password = document.getElementById("txtPassword").value;

            if (!username || !fullName || !email || !password) {
                showError("Lütfen tüm alanları doldurun.");
                return;
            }

            const payload = {
                Username: username,
                FullName: fullName,
                Email: email,
                Password: password
            };

            fetch('/api/auth/register', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify(payload)
            })
            .then(response => response.json())
            .then(data => {
                if (data.success) {
                    window.location.href = "/login?registered=true";
                } else {
                    showError(data.message || "Kayıt işlemi sırasında bir hata oluştu.");
                }
            })
            .catch(error => {
                console.error("API Hatası:", error);
                showError("Sunucu ile bağlantı kurulamadı. Lütfen daha sonra tekrar deneyin.");
            });
        }

        function showError(message) {
            document.getElementById("modalErrorMessage").innerText = message;
            const errorModal = new bootstrap.Modal(document.getElementById('errorModal'));
            errorModal.show();
        }
    </script>
</asp:Content>
