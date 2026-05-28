<%@ Page Title="Giriş Yap" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="moodify_ai_app.Pages.Auth.Login" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="row justify-content-center mt-5">
        <div class="col-md-4">
            <div id="registrationSuccessAlert" class="alert alert-success d-none mb-4 shadow-sm" role="alert" style="background-color: var(--primary-color); color: #000; border: none;">
                <span class="material-symbols-rounded align-middle me-2">check_circle</span>Kayıt işleminiz başarılı! Şimdi giriş yapabilirsiniz.
            </div>

            <div class="card shadow-lg border-0 rounded-4" style="background-color: var(--bg-surface); color: var(--text-primary);">
                <div class="card-body p-5">
                    <div class="text-center mb-4">
                        <span class="material-symbols-rounded text-primary-spotify" style="font-size: 48px;">login</span>
                        <h3 class="card-title mt-2 fw-bold">Giriş Yap</h3>
                        <p class="text-muted">Moodify AI ile duygularınızı yönetmeye başlayın.</p>
                    </div>
                    
                    <%-- İç form kullanılamaz: Site.Master zaten <form runat="server"> sarıyor; iç içe form Enter'da postback yapar. --%>
                    <div id="loginForm">
                    <div class="mb-3">
                        <label for="txtUsername" class="form-label text-center d-block">Kullanıcı Adı veya E-posta</label>
                        <input type="text" class="spotify-input w-100" id="txtUsername" autocomplete="username" placeholder="Kullanıcı adınızı girin" required />
                    </div>
                    
                    <div class="mb-4">
                        <label for="txtPassword" class="form-label text-center d-block">Şifre</label>
                        <div class="input-group">
                            <input type="password" class="spotify-input rounded-end-0 border-end-0" style="width: calc(100% - 50px);" id="txtPassword" autocomplete="current-password" placeholder="Şifrenizi girin" required />
                            <button class="btn btn-outline-secondary d-flex align-items-center justify-content-center border-start-0" type="button" id="togglePassword" style="width: 50px; background-color: var(--bg-surface); border-color: var(--border-color); color: var(--text-muted);" onclick="togglePasswordVisibility('txtPassword', 'toggleIconLogin')">
                                <span class="material-symbols-rounded" id="toggleIconLogin" style="font-size: 20px;">visibility</span>
                            </button>
                        </div>
                    </div>
                    
                    <div class="d-grid mb-4">
                        <button type="button" id="btnLogin" class="btn-primary-spotify w-100 d-flex justify-content-center align-items-center">
                            <span id="btnLoginText">Giriş Yap</span>
                            <span id="btnLoginSpinner" class="spinner-border spinner-border-sm ms-2 d-none" role="status" aria-hidden="true"></span>
                        </button>
                    </div>
                    </div>

                    <div class="text-center">
                        <p class="mb-0 text-muted">Hesabınız yok mu? <a href="/register" class="text-primary-spotify fw-bold text-decoration-none">Kayıt Ol</a></p>
                    </div>
                </div>
            </div>
        </div>
    </div>

    <!-- Error Modal -->
    <div class="modal fade" id="errorModal" tabindex="-1" aria-labelledby="errorModalLabel" aria-hidden="true">
        <div class="modal-dialog modal-dialog-centered">
            <div class="modal-content border-0 shadow" style="background-color: var(--bg-surface); color: var(--text-primary);">
                <div class="modal-header border-0" style="background-color: var(--danger-color);">
                    <h5 class="modal-title" id="errorModalLabel"><span class="material-symbols-rounded align-middle me-2">error</span>Giriş Başarısız</h5>
                    <button type="button" class="btn-close btn-close-white" data-bs-dismiss="modal" aria-label="Close"></button>
                </div>
                <div class="modal-body p-4 text-center">
                    <p id="modalErrorMessage" class="mb-0 fs-5"></p>
                </div>
                <div class="modal-footer border-0 justify-content-center">
                    <button type="button" class="btn-secondary-spotify" data-bs-dismiss="modal">Kapat</button>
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

            document.getElementById("btnLogin").addEventListener("click", login);
            document.getElementById("loginForm").addEventListener("keydown", function(e) {
                if (e.key === "Enter") {
                    e.preventDefault();
                    login();
                }
            });
        });

        function togglePasswordVisibility(inputId, iconId) {
            const input = document.getElementById(inputId);
            const icon = document.getElementById(iconId);
            if (input.type === "password") {
                input.type = "text";
                icon.innerText = "visibility_off";
            } else {
                input.type = "password";
                icon.innerText = "visibility";
            }
        }

        function login() {
            const username = document.getElementById("txtUsername").value;
            const password = document.getElementById("txtPassword").value;

            if (!username || !password) {
                showError("Lütfen kullanıcı adı ve şifre girin.");
                return;
            }

            const btn = document.getElementById("btnLogin");
            const btnText = document.getElementById("btnLoginText");
            const btnSpinner = document.getElementById("btnLoginSpinner");

            function resetBtn() {
                btn.disabled = false;
                btnText.innerText = "Giriş Yap";
                btnSpinner.classList.add("d-none");
            }

            // Loading state
            btn.disabled = true;
            btnText.innerText = "Giriş Yapılıyor...";
            btnSpinner.classList.remove("d-none");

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
                    resetBtn();
                    showError(data.message || "Giriş yapılamadı.");
                }
            })
            .catch(error => {
                console.error("API Hatası:", error);
                resetBtn();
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
