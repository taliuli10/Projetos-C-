# Roteiro do ERP

## Primeiro ciclo

- [x] Painel, login e cadastro de produtos com o estilo visual definido no guia de UI e UX.
- [x] Clientes e fornecedores básicos, compra com recebimento e título a pagar, venda com reserva, expedição e título a receber.
- [x] Consulta de saldo por depósito, liberações de reserva em cancelamento e baixa integral de títulos.
- [x] Histórico de entradas e saídas por pedido e resumo de compras e vendas por período com CSV.
- [x] Categorias e unidades vinculadas ao produto, com proteção da unidade após o primeiro registro de estoque ou pedido.
- [x] Empresas e filiais, vínculo do depósito à filial e seleção do local operacional.
- [x] Transportadoras, despacho por expedição, referência de rastreio e confirmação do recebedor.
- [ ] Completar cadastros de serviços e tabelas de preço.
- [x] Ordens de compra e venda com vários itens, descontos por item, reserva integral e recebimentos ou expedições parciais.
- [x] Devoluções parciais ou totais de recebimentos e expedições, com estoque e estorno financeiro vinculados.
- [x] Solicitação de cotação, comparação de propostas e conversão em ordem de compra. Aprovação administrativa de pedidos e ordens a partir da alçada configurada.
- [x] Cadastro de depósitos, transferências, ajustes com motivo e estoque mínimo por depósito.
- [x] Inventário físico por produto e depósito, contagem, cancelamento e conciliação com proteção de reservas e registro de diferenças.
- [ ] Avaliar lote, validade e números de série conforme a operação.
- [x] Caixa e banco fictício com baixas, conciliação por linha de extrato, títulos vencidos e fluxo previsto por vencimento.
- [x] Relatórios de estoque por local, abaixo do mínimo, compras a receber, vendas por cliente e fluxo previsto, com exportação CSV.
- [x] Condições de pagamento e parcelamento de títulos com baixas individuais e conciliação.
- [x] Centros de custo, classificação de pedidos e relatório financeiro por centro.
- [x] Margem comercial estimada por produto e período, incluindo devoluções e indicação de custo indisponível.

## Implantação e segurança

- [x] Hash de senha com salt, bloqueio temporário, cadastro pendente, permissões de consulta e gravação e trilha de auditoria inicial.
- [x] Backup LocalDB com checksum e restauração em base separada verificada com DBCC CHECKDB e testes dos dados recuperados.
- [ ] Definir permissões por cargo e filial, recuperação de contas e política de retenção da auditoria.
- [x] Teste local de concorrência com duas sessões tentando baixar o mesmo título.
- [ ] Testar duas estações Windows em rede com servidor compartilhado.
- [ ] Mover autenticação e operações para um serviço intermediário, restringir o acesso direto ao banco e validar a segurança antes do uso multiusuário.
- [ ] Validar escala do Windows, teclado e leitor de tela. Completar instalação, atualização, importação e exportação.

## Módulos por operação

- [x] Emissão e cancelamento de documentos fictícios de vendas, com registro do motivo, para a empresa de demonstração em Vitória–ES.
- [ ] Fiscal e contabilidade de demonstração. Definir regime, localidades, documentos necessários, integração, plano de contas, fechamento e relatórios contábeis.
- [ ] Avaliar produção, PDV, logística, serviços, CRM, RH e folha, patrimônio e manutenção.
- [ ] Definir integrações com bancos, pagamentos, e-commerce, marketplaces, contabilidade e planilhas.
