// ===== Configuração e estado =====


// No Docker o front roda na porta 8081 e a API na 8080; rodando pelo Rider, a API fica na 7251
const API = location.port === "8081" ? "http://localhost:8080" : "https://localhost:7251";

let token = null;
let refreshToken = null;

const formLogin = document.getElementById("form-login");
const mensagem = document.getElementById("mensagem");

// ===== Funções de apoio =====

// Troca o token vencido por um novo usando o refresh token
async function renovarTokenAsync() {
    const resposta = await fetch(`${API}/auth/renovar`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ token, refreshToken })
    });

    if (!resposta.ok)
        return false;

    const dados = await resposta.json();
    token = dados.token;
    refreshToken = dados.refreshToken;
    return true;
}

// Chama a API com o token; se vier 401, renova e tenta de novo uma vez
async function chamarApiAsync(caminho, opcoes = {}) {
    const enviar = () => fetch(`${API}${caminho}`, {
        ...opcoes,
        headers: { ...opcoes.headers, "Authorization": `Bearer ${token}` }
    });

    const resposta = await enviar();
    if (resposta.status !== 401)
        return resposta;

    if (await renovarTokenAsync())
        return await enviar();

    voltarParaLogin();
    return resposta;
}

// Apaga os tokens e mostra só a tela de login
function voltarParaLogin() {
    token = null;
    refreshToken = null;

    for (const tela of document.querySelectorAll("section"))
        tela.hidden = true;

    document.getElementById("tela-login").hidden = false;
    mensagem.textContent = "Sua sessão expirou, entre novamente";
}

// Busca as contas do usuário e monta a lista na tela
async function carregarContas() {
    const resposta = await chamarApiAsync("/Conta");

    const pagina = await resposta.json();
    const lista = document.getElementById("lista-contas");
    lista.innerHTML = "";

    for (const conta of pagina.itens) {
        const item = document.createElement("li");
        item.textContent = `${conta.numero} - ${conta.nome}: R$ ${conta.saldo}`;
        lista.appendChild(item);
    }
}

// ===== Tela: login =====

// Envia e-mail e senha e guarda os tokens recebidos
formLogin.addEventListener("submit", async (evento) => {
    evento.preventDefault();

    const email = document.getElementById("email").value;
    const senha = document.getElementById("senha").value;

    const resposta = await fetch(`${API}/auth/login`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ email, senha })
    });

    if (!resposta.ok) {
        const problema = await resposta.json();

        if (problema.detail)
            mensagem.textContent = problema.detail;
        else
            mensagem.textContent = "E-mail ou senha inválidos";

        return;
    }

    const dados = await resposta.json();
    token = dados.token;
    refreshToken = dados.refreshToken;
    
    document.getElementById("tela-login").hidden = true;
    document.getElementById("tela-contas").hidden = false;
    await carregarContas();
});

// ===== Tela: contas =====

// Cria uma conta nova e atualiza a lista
document.getElementById("form-conta").addEventListener("submit", async (evento) => {
    evento.preventDefault();

    const nome = document.getElementById("conta-nome").value;
    const cpf = document.getElementById("conta-cpf").value;
    const mensagemConta = document.getElementById("mensagem-conta");

    const resposta = await chamarApiAsync("/Conta", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ nome, cpf })
    });

    if (!resposta.ok) {
        const problema = await resposta.json();

        if (problema.detail)
            mensagemConta.textContent = problema.detail;
        else
            mensagemConta.textContent = "Não foi possível criar a conta";

        return;
    }

    mensagemConta.textContent = "Conta criada!";
    evento.target.reset();
    await carregarContas();
});

// ===== Tela: depósito =====

// Abre a tela de depósito
document.getElementById("botao-ir-deposito").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-deposito").hidden = false;
});

// Volta para a tela de contas
document.getElementById("deposito-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-deposito").hidden = true;
});

// Envia o depósito para a API
document.getElementById("form-deposito").addEventListener("submit", async (evento) => {
    evento.preventDefault();
    
    const numeroConta = Number(document.getElementById("conta-numero").value);
    const valor = Number(document.getElementById("valor-deposito").value);
    const mensagemDeposito = document.getElementById("mensagem-deposito");
    
    const resposta = await chamarApiAsync("/lancamento/deposito", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({numeroConta, valor})
    });

    if (!resposta.ok) {
        const problema = await resposta.json();

        if (problema.detail)
            mensagemDeposito.textContent = problema.detail;
        else
            mensagemDeposito.textContent = "Não foi possível fazer o depósito";

        return;
    }

    mensagemDeposito.textContent = "Depósito feito com sucesso!";
    evento.target.reset();
    await carregarContas();

    document.getElementById("tela-deposito").hidden = true;
    document.getElementById("tela-contas").hidden = false;
});

// ===== Tela: saque =====

// Abre a tela de saque
document.getElementById("botao-ir-saque").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-saque").hidden = false;
});

// Volta para a tela de contas
document.getElementById("saque-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-saque").hidden = true;
});

// Envia o saque para a API
document.getElementById("form-saque").addEventListener("submit", async (evento) => {
    evento.preventDefault();

    const numeroConta = Number(document.getElementById("saque-numero").value);
    const valor = Number(document.getElementById("saque-valor").value);
    const mensagemSaque = document.getElementById("mensagem-saque");

    const resposta = await chamarApiAsync("/Lancamento/saque", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ numeroConta, valor })
    });

    if (!resposta.ok) {
        const problema = await resposta.json();

        if (problema.detail)
            mensagemSaque.textContent = problema.detail;
        else
            mensagemSaque.textContent = "Não foi possível fazer o saque";

        return;
    }

    mensagemSaque.textContent = "Saque feito com sucesso!";
    evento.target.reset();
    await carregarContas();

    document.getElementById("tela-saque").hidden = true;
    document.getElementById("tela-contas").hidden = false;
});

// ===== Tela: transferência =====

// Abre a tela de transferência
document.getElementById("botao-ir-transferencia").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-transferencia").hidden = false;
});

// Volta para a tela de contas
document.getElementById("transferencia-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-transferencia").hidden = true;
});

// Envia a transferência para a API
document.getElementById("form-transferencia").addEventListener("submit", async (evento) => {
    evento.preventDefault();

    const numeroContaOrigem = Number(document.getElementById("transferencia-origem").value);
    const numeroContaDestino = Number(document.getElementById("transferencia-destino").value);
    const valor = Number(document.getElementById("transferencia-valor").value);
    const descricao = document.getElementById("transferencia-descricao").value;
    const mensagemTransferencia = document.getElementById("mensagem-transferencia");

    const resposta = await chamarApiAsync("/Lancamento", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ numeroContaOrigem, numeroContaDestino, valor, descricao })
    });

    if (!resposta.ok) {
        const problema = await resposta.json();

        if (problema.detail)
            mensagemTransferencia.textContent = problema.detail;
        else
            mensagemTransferencia.textContent = "Não foi possível fazer a transferência";

        return;
    }

    mensagemTransferencia.textContent = "Transferência feita com sucesso!";
    evento.target.reset();
    await carregarContas();

    document.getElementById("tela-transferencia").hidden = true;
    document.getElementById("tela-contas").hidden = false;
});
