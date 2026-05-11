<%@ Page Title="Login" Language="C#" MasterPageFile="~/Pages/Site/Site.Master" AutoEventWireup="true" CodeBehind="Login.aspx.cs" Inherits="moodify_ai_app.Pages.Auth.Login" %>

<asp:Content ID="BodyContent" ContentPlaceHolderID="MainContent" runat="server">
    <div class="row justify-content-center mt-5">
        <div class="col-md-4">
            <div class="card shadow-sm">
                <div class="card-body">
                    <h3 class="card-title text-center mb-4">Giriş Yap</h3>
                    
                    <div id="alertMessage" class="alert d-none" role="alert"></div>

                    <div class="mb-3">
                        <label for="txtUsername" class="form-label">Kullanıcı Adı</label>
                        <input type="text" class="form-control" id="txtUsername" placeholder="Kullanıcı adınızı girin" />
                    </div>
                    
                    <div class="mb-3">
                        <label for="txtPassword" class="form-label">Şifre</label>
                        <input type="password" class="form-control" id="txtPassword" placeholder="Şifrenizi girin" />
                    </div>
                    
                    <div class="d-grid">
                        <button type="button" class="btn btn-primary" onclick="login()">Giriş Yap</button>
                    </div>
                </div>
            </div>
        </div>
    </div>

    <script>
        function login() {
            const username = document.getElementById("txtUsername").value;
            const password = document.getElementById("txtPassword").value;
            const alertBox = document.getElementById("alertMessage");

            fetch('/api/auth/login', {
                method: 'POST',
                headers: {
                    'Content-Type': 'application/json'
                },
                body: JSON.stringify({ Username: username, Password: password })
            })
            .then(response => response.json())
            .then(data => {
                alertBox.classList.remove("d-none", "alert-danger", "alert-success");
                
                if (data.success) {
                    alertBox.classList.add("alert-success");
                    alertBox.innerText = "Başarılı! Token: " + data.data.token;
                    // Başarılı girişte yönlendirme veya token kaydetme yapılabilir
                    // localStorage.setItem("token", data.data.token);
                } else {
                    alertBox.classList.add("alert-danger");
                    alertBox.innerText = "Hata: " + data.message;
                }
            })
            .catch(error => {
                console.error("API Hatası:", error);
                alertBox.classList.remove("d-none");
                alertBox.classList.add("alert-danger");
                alertBox.innerText = "Sunucu ile bağlantı kurulamadı.";
            });
        }
    </script>
</asp:Content>
