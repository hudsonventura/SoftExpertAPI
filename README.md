# SoftExpertAPI
  
<p align="center">
    <img src="src/dotnet-logo.svg" alt="Dotnet Logo" width="66">
	<img src="src/se-logo.svg" alt="SoftExpert Logo" width="300">
</p>
  
SoftExpertAPI é uma biblioteca em .NET / C# que abstrai a comunicação SOAP e REST com a API do SoftExpert SE Suite.  
Esta biblioteca não está completa e será desenvolvida conforme necessidades e pedidos.

Direitos reservados a https://www.softexpert.com/

Documentação original: https://developer.softexpert.com/docs/data-integration/getting-started/platform-overview/

Contato: `hudsonventura@outlook.com`

### Obs.: Testado no SoftExpert 2, 3.0 e 3.1

## Get Started

```bash
dotnet add package SoftExpertAPI
```

```csharp
using SoftExpertAPI;
```

Pacote NuGet: [https://www.nuget.org/packages/SoftExpertAPI/](https://www.nuget.org/packages/SoftExpertAPI/)

### Instanciação

A configuração e instanciação das classes estão documentadas em:

**[docs/Instanciacao.md](docs/Instanciacao.md)**

Resumo:

```csharp
SoftExpertAPI.Configurations configs = new Configurations()
{
    baseUrl = "https://se.dominio.com.br",
    login = "usuario",
    pass = "senha",
    domain = "SE Suite",
    token = "SEU_TOKEN",
    timeout = 30000, //opcional: Para chamadas REST e SOAP
    downloader = minhaImplementacaoIFileDownload, // opcional: anexos em diretório controlado
    proxy = new ProxySettings // Opcional: omita ou deixe url vazio para não usar proxy
    {
        url = "proxy.corp:8080",
        type = ProxyType.Http,
        login = "usuario_proxy",
        pass = "senha_proxy",
    }
};
SoftExpertWorkflowApi wfAPI = new SoftExpertWorkflowApi(configs);
```

### Exemplo rápido

```csharp
try
{
    string WorkflowID = wfAPI.newWorkflow("CCF", "Teste de integração", "sistema.teste");
}
catch (SoftExpertException erro)
{
    // Erro retornado pela API SoftExpert
    Console.WriteLine(erro.Message);
}
catch (Exception erro)
{
    // Falha genérica (rede, configuração, etc.)
    Console.WriteLine(erro.Message);
}
```

## Documentação das funções

Cada função pública possui um arquivo próprio com explicação, parâmetros, retorno e exemplo:

**[docs/README.md](docs/README.md)**

Conjuntos de dados necessários no SoftExpert: **[docs/ConjuntosDeDados.md](docs/ConjuntosDeDados.md)**

### Workflow (`SoftExpertWorkflowApi`)
Para as funções abaixo, considerar o instanciamento do objeto abaixo:
``` C#
SoftExpertWorkflowApi wfAPI = new SoftExpertWorkflowApi(configs);
```
| Função | Diretório controlado | Conjunto de dados | Objetivo |
| --- | :---: | :---: | --- |
| [newWorkflow](docs/workflow/newWorkflow.md) | | | Criar instância de processo |
| [newAssocWorkflow](docs/workflow/newAssocWorkflow.md) | | | Associar instância de workflow a outra |
| [cancelWorkflow](docs/workflow/cancelWorkflow.md) | | | Cancelar instância |
| [executeActivity](docs/workflow/executeActivity.md) | | | Executar atividade |
| [newAttachment](docs/workflow/newAttachment.md) | | | Anexar arquivo no menu de anexos |
| [ListAttachmentFromInstance](docs/workflow/ListAttachmentFromInstance.md) | ✔ | ✔ | Listar anexos da instância |
| [GetFileFromOID](docs/workflow/GetFileFromOID.md) | ✔ | ✔ | Obter arquivo a partir do OID |
| [editEntityRecord](docs/workflow/editEntityRecord.md) | | | Editar campos do formulário |
| [newChildEntityRecord](docs/workflow/newChildEntityRecord.md) | | | Criar registro em grid |
| [editChildEntityRecord](docs/workflow/editChildEntityRecord.md) | | | Editar registro em grid |
| [newTableRecord](docs/workflow/newTableRecord.md) | | | Criar registro de tabela (Form) |
| [editTableRecord](docs/workflow/editTableRecord.md) | | | Editar registro de tabela (Form) |
| [deleteTableRecord](docs/workflow/deleteTableRecord.md) | | | Excluir registro de tabela (Form) |
| [addHistoryComment](docs/workflow/addHistoryComment.md) | | | Adicionar comentário no histórico |
| [unlinkActivityFromUser](docs/workflow/unlinkActivityFromUser.md) | | | Desassociar atividade do usuário |
| [reactivateWorkflow](docs/workflow/reactivateWorkflow.md) | | ✔ | Reativar instância |
| [returnWorkflow](docs/workflow/returnWorkflow.md) | | ✔ | Retornar para uma atividade |
| [finishWorkflow](docs/workflow/finishWorkflow.md) | | ✔ | Encerrar instância |
| [delegateWorkflow](docs/workflow/delegateWorkflow.md) | | ✔ | Delegar atividade |
| [AlterUserStart](docs/workflow/AlterUserStart.md) | | | Alterar usuário iniciador |
| [GetWorflowStatus](docs/workflow/GetWorflowStatus.md) | | ✔ | Consultar status da instância |
| [GetCurrentActivities](docs/workflow/GetCurrentActivities.md) | | ✔ | Listar atividades em andamento |
| [GetActivitiesFromInstance](docs/workflow/GetActivitiesFromInstance.md) | | ✔ | Listar atividades da instância |

### Administração (`SoftExpertAdminApi`)
Para as funções abaixo, considerar o instanciamento do objeto abaixo:
``` C#
SoftExpertAdminApi adAPI = new SoftExpertAdminApi(configs);
```
| Função | Objetivo |
| --- | --- |
| [enableUser](docs/admin/enableUser.md) | Habilitar usuário |
| [disableUser](docs/admin/disableUser.md) | Desabilitar usuário |

### Genérico (`SoftExpertGenericApi`)
Para as funções abaixo, considerar o instanciamento do objeto abaixo:
``` C#
SoftExpertGenericApi genAPI = new SoftExpertGenericApi(configs);
```
| Função | Licença de gestão | Objetivo |
| --- | :---: | --- |
| [newTeam](docs/generic/newTeam.md) | | Criar nova equipe |
| [addUserToTeam](docs/generic/addUserToTeam.md) | | Adicionar usuário a uma equipe |
| [removeUserFromTeam](docs/generic/removeUserFromTeam.md) | | Remover usuário de uma equipe |
| [setTeamPermissions](docs/generic/setTeamPermissions.md) | ✔ | Definir permissões de segurança da equipe |

### Conjunto de dados (`SoftExpertDataSetApi`)
Para as funções abaixo, considerar o instanciamento do objeto abaixo.
As configs deve ter sido configurada a props `url` e `token`.
``` C#
SoftExpertDataSetApi dsAPI = new SoftExpertDataSetApi(configs);
```
| Função | Objetivo |
| --- | --- |
| [Query](docs/dataset/Query.md) | Consultar um conjunto de dados via REST |

## Observações

- Funções iniciadas com letra minúscula (`newWorkflow`) espelham APIs originais do SoftExpert.
- Funções iniciadas com letra maiúscula (`AlterUserStart`) possuem implementação própria e/ou usam endpoints/datasets do SoftExpert.
- ✔ **Diretório controlado**: requer implementação de `IFileDownload` em `configs.downloader`.
- ✔ **Conjunto de dados**: requer criação do conjunto de dados correspondente no SoftExpert — ver [docs/ConjuntosDeDados.md](docs/ConjuntosDeDados.md).
- ✔ **Licença de gestão**: requer licença de gestão e uma sessão de gestão disponível no SoftExpert.
