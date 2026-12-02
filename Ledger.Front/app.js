const API = "https://localhost:7251";

let token = null;
let refreshToken = null;

const formLogin = document.getElementById("form-login");
const mensagem = document.getElementById("mensagem");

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

function voltarParaLogin() {
    token = null;
    refreshToken = null;

    for (const tela of document.querySelectorAll("section"))
        tela.hidden = true;

    document.getElementById("tela-login").hidden = false;
    mensagem.textContent = "Sua sessão expirou, entre novamente";
}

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

document.getElementById("botao-ir-deposito").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-deposito").hidden = false;
});

document.getElementById("deposito-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-deposito").hidden = true;
});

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

document.getElementById("botao-ir-saque").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-saque").hidden = false;
});

document.getElementById("saque-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-saque").hidden = true;
});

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

document.getElementById("botao-ir-transferencia").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = true;
    document.getElementById("tela-transferencia").hidden = false;
});

document.getElementById("transferencia-para-contas").addEventListener("click", () => {
    document.getElementById("tela-contas").hidden = false;
    document.getElementById("tela-transferencia").hidden = true;
});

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
