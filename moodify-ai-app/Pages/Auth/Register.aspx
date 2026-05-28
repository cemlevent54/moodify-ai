<%@ Page Title="Kayıt Ol" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Register.aspx.cs" Inherits="moodify_ai_app.Pages.Auth.Register" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="row justify-content-center mt-5">
        <div class="col-md-8 col-lg-7">
            <div class="card shadow-lg border-0 rounded-4" style="background-color: var(--bg-surface); color: var(--text-primary);">
                <div class="card-body p-5">
                    <div class="text-center mb-4">
                        <span class="material-symbols-rounded text-primary-spotify" style="font-size: 48px;">person_add</span>
                        <h3 class="card-title mt-2 fw-bold">Yeni Hesap Oluştur</h3>
                        <p class="text-muted">Moodify AI'ya katılın ve ruh halinizi keşfedin.</p>
                    </div>
                    
                    <div id="registerForm">
                    <div class="row">
                        <!-- Sol Kolon: Kullanıcı Adı ve Ad Soyad -->
                        <div class="col-md-6">
                            <div class="mb-3">
                                <label for="txtUsername" class="form-label text-center d-block">Kullanıcı Adı</label>
                                <input type="text" class="spotify-input w-100" id="txtUsername" autocomplete="username" placeholder="Kullanıcı adınızı seçin" required />
                            </div>

                            <div class="mb-3">
                                <label for="txtFullName" class="form-label text-center d-block">Ad Soyad</label>
                                <input type="text" class="spotify-input w-100" id="txtFullName" autocomplete="name" placeholder="Tam adınızı girin" required />
                            </div>
                        </div>

                        <!-- Sağ Kolon: E-posta ve Şifre -->
                        <div class="col-md-6">
                            <div class="mb-3">
                                <label for="txtEmail" class="form-label text-center d-block">E-posta Adresi</label>
                                <input type="email" class="spotify-input w-100" id="txtEmail" autocomplete="email" placeholder="ornek@email.com" required />
                            </div>
                            
                            <div class="mb-4">
                                <label for="txtPassword" class="form-label text-center d-block">Şifre</label>
                                <div class="input-group">
                                    <input type="password" class="spotify-input rounded-end-0 border-end-0" style="width: calc(100% - 50px);" id="txtPassword" autocomplete="new-password" placeholder="Güçlü bir şifre belirleyin" required />
                                    <button class="btn btn-outline-secondary d-flex align-items-center justify-content-center border-start-0" type="button" id="togglePasswordReg" style="width: 50px; background-color: var(--bg-surface); border-color: var(--border-color); color: var(--text-muted);" onclick="togglePasswordVisibility('txtPassword', 'toggleIconReg')">
                                        <span class="material-symbols-rounded" id="toggleIconReg" style="font-size: 20px;">visibility</span>
                                    </button>
                                </div>
                                <div class="form-text mt-2 text-muted" style="font-size: 0.8rem;">
                                    Şifreniz en az 8 karakter olmalı, büyük/küçük harf, rakam ve özel karakter içermelidir.
                                </div>
                            </div>
                        </div>
                    </div>
                    
                    <div class="d-grid mb-4">
                        <button type="button" id="btnRegister" class="btn-primary-spotify w-100 d-flex justify-content-center align-items-center">
                            <span id="btnRegisterText">Kayıt Ol</span>
                            <span id="btnRegisterSpinner" class="spinner-border spinner-border-sm ms-2 d-none" role="status" aria-hidden="true"></span>
                        </button>
                    </div>
                    </div>

                    <div class="text-center">
                        <p class="mb-0 text-muted">Zaten hesabınız var mı? <a href="/login" class="text-primary-spotify fw-bold text-decoration-none">Giriş Yap</a></p>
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
                    <h5 class="modal-title" id="errorModalLabel"><span class="material-symbols-rounded align-middle me-2">error</span>Kayıt Başarısız</h5>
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
            document.getElementById("btnRegister").addEventListener("click", register);
            document.getElementById("registerForm").addEventListener("keydown", function(e) {
                if (e.key === "Enter") {
                    e.preventDefault();
                    register();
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

        function register() {
            const username = document.getElementById("txtUsername").value;
            const fullName = document.getElementById("txtFullName").value;
            const email = document.getElementById("txtEmail").value;
            const password = document.getElementById("txtPassword").value;

            if (!username || !fullName || !email || !password) {
                showError("Lütfen tüm alanları doldurun.");
                return;
            }

            const btn = document.getElementById("btnRegister");
            const btnText = document.getElementById("btnRegisterText");
            const btnSpinner = document.getElementById("btnRegisterSpinner");

            function resetBtn() {
                btn.disabled = false;
                btnText.innerText = "Kayıt Ol";
                btnSpinner.classList.add("d-none");
            }

            // Loading state
            btn.disabled = true;
            btnText.innerText = "Kaydediliyor...";
            btnSpinner.classList.remove("d-none");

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
                    resetBtn();
                    showError(data.message || "Kayıt işlemi sırasında bir hata oluştu.");
                }
            })
            .catch(error => {
                console.error("API Hatası:", error);
                resetBtn();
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
