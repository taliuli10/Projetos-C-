# Projeto ERP

A versão de desenvolvimento atual é a [v0.2.0](v0.2.0/), com o primeiro ciclo de compras, vendas, estoque e financeiro. Veja as [instruções de instalação](v0.2.0/README.md) e o [roteiro](ROTEIRO.md).

A versão inicial é a [v0.1.0](v0.1.0/). Ela contém o login, a área de trabalho, o cadastro de produtos, os scripts de banco e o [guia de UI e UX](v0.1.0/docs/Guia%20de%20UI%20e%20UX%20do%20ERP.pdf).

Para executar essa versão, abra [Loader Completo.slnx](v0.1.0/Loader%20Completo.slnx) no Visual Studio Community. O projeto usa Windows Forms com .NET Framework 4.8 e SQL Server Express LocalDB.

## Padrão de versões

- Mantenha cada versão em uma pasta diretamente dentro de `Projeto-ERP`, com o nome `vMAIOR.MENOR.CORREÇÃO`.
- Use a versão publicada mais recente como ponto de partida para a próxima pasta. Inclua a solução, o código, os scripts, os recursos necessários à compilação e a documentação dentro da versão correspondente.
- Use o número de correção para ajustes compatíveis, o menor para novas funcionalidades compatíveis e o maior para mudanças incompatíveis. Por exemplo, `v0.1.1`, `v0.2.0` e `v1.0.0`.
- Valide cada entrega antes de publicar e publique as etapas em commits separados. Ao concluir uma nova versão, atualize este índice.
- Preserve as versões publicadas como referência. Em novas versões, mantenha fora do Git as pastas locais `.vs`, `bin` e `obj`.
