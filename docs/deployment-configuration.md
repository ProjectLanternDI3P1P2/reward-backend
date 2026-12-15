# Configuration des communications — Reward

Référence : [architecture des communications](architecture/ARCHITECTURE_DES_COMMUNICATIONS_MICROSERVICES.fr.md), ADR-GLOB-002, 006, 008 et 009.

Cette configuration décrit la cible, même lorsque les adaptateurs sont absents.
Les futures implémentations devront lire ces sections via la configuration .NET.
Ajouter une clé ne crée pas le client, le consommateur ou l'instrumentation.
Le Compose de `frontend-game` fournit les valeurs de déploiement.

## gRPC sortant

Aucun appel gRPC sortant dans la matrice cible. Les anciennes sections
`Player`/`Placeholder` sont retirées des paramètres de déploiement.

## RabbitMQ

Paramètres communs : `RabbitMq__Enabled`, `RabbitMq__HostName`,
`RabbitMq__Port`, `RabbitMq__VirtualHost`, `RabbitMq__UserName`,
`RabbitMq__Password`, `RabbitMq__ExchangeName`.
Exchange de ce service : `rewards.events`.

File réservée : `rewards.events.v1`.
Les futurs consommateurs lisent `RabbitMq__QueueName`,
`RabbitMq__PrefetchCount=16`, `RabbitMq__DeadLetterExchangeName=lantern.dead-letter`,
`RabbitMq__DeadLetterQueueName=rewards.events.v1.dead` et les bindings indexés
`RabbitMq__Subscriptions__N__ExchangeName` / `RabbitMq__Subscriptions__N__RoutingKey` :

| N | Exchange | Routing key |
| --- | --- | --- |
| 0 | `combat.events` | `combat.consumable-used.v1` |

Le broker prépare ces files et bindings. Les futurs consommateurs doivent utiliser
les acquittements manuels après traitement et dédupliquer les messages. La politique
locale des files quorum limite les redélivrances à 5, puis dead-letter ; les messages
expirent après 7 jours. La DLQ conserve les messages sans expiration automatique.

### XP de combat

Le processus de calcul et d’envoi de l’XP utilise la connexion RabbitMQ commune
et son propre interrupteur `RabbitMq__ConsumeCombatXp` (désactivé par défaut).
Le réglage `RabbitMq__Enabled` des objets peut rester désactivé.

1. Publier `Dungeon.Contracts` 9.0.0 pour la compilation de Reward puis
   `Reward.Contracts` 7.0.0 pour Progression. La version 6.0.0 prévue par
   [la PR de publication de l’inventaire](https://github.com/ProjectLanternDI3P1P2/reward-backend/pull/83)
   précède l’ajout de l’XP. Vérifier la présence de `reward_combat_xp_v1.proto`
   dans le package consommé par Progression. Les clés de routage restent en v1.
2. Appliquer la migration `AddCombatXpRoll`. Provisionner dans le même vhost
   les deux routes durables ci-dessous avant d’activer les producteurs.
3. Donner au compte Reward le droit de lire sa file et d’écrire dans
   `rewards.progression`. Activer `RabbitMq__ConsumeCombatXp=true`.

| Flux | Exchange | Clé | Configuration Reward |
| --- | --- | --- | --- |
| Entrée de Dungeon | `dungeon.progression` | `dungeon.combat-resolved.v1` | `RabbitMq__CombatResolvedQueueName=reward.combat-resolved` |
| Sortie vers Progression | `rewards.progression` | `rewards.combat-xp.v1` | `RabbitMq__CombatXpExchangeName=rewards.progression` |

Chaque corps est un Protobuf direct. Le champ `message_id` correspond à la
propriété AMQP du même nom. Les messages invalides sont rejetés sans remise en
file. Les victoires sont acquittées après la transaction PostgreSQL. Une ligne
`combat_xp_roll` dont `published_at_utc` reste nul attend la confirmation du
broker. Vérifier la file de destination et ses liaisons en cas de retard.
Le redémarrage du processus reprend automatiquement ces envois.

## Autres paramètres fournis par Compose

- `ConnectionStrings__DefaultConnection` : uniquement la base de ce service.
- `Kestrel__Endpoints__Http__Url=http://+:8080`, `Protocols=Http1`.
- `Kestrel__Endpoints__Grpc__Url=http://+:8081`, `Protocols=Http2`.
- `Cors__AllowedOrigins__0` et `__1` : origines des deux fronts locaux.
- `Serilog__MinimumLevel__Default` : niveau de logs.
- `OTEL_SERVICE_NAME=rewards`.
- Variables standard réservées à l'instrumentation OpenTelemetry :
  `OTEL_RESOURCE_ATTRIBUTES`, `OTEL_SDK_DISABLED`, `OTEL_EXPORTER_OTLP_ENDPOINT`,
  `OTEL_EXPORTER_OTLP_PROTOCOL`, `OTEL_TRACES_EXPORTER`, `OTEL_METRICS_EXPORTER`,
  `OTEL_LOGS_EXPORTER`, `OTEL_TRACES_SAMPLER`.
  SDK désactivé par défaut ; aucun collecteur installé. Pour l'activer, fournir
  un endpoint joignable depuis le réseau interne et intégrer le SDK dans le service.

Keycloak est validé à la gateway (ADR-GLOB-004), pas dans ce service :
aucune variable de validation JWT ou de client secret n'est injectée ici.

## Image et contrats privés

Le Dockerfile expose 8080 et 8081 en interne ; Compose ne les publie pas sur l'hôte.
`NuGet.config` réserve les packages de contrats à GitHub Packages.
Les identifiants passent par le secret BuildKit `github_packages_credentials`,
injecté dans `NuGetPackageSourceCredentials_github`, au format
`Username=<login>;Password=<token>;ValidAuthenticationTypes=Basic`.
Ne pas mettre de jeton dans un ARG, une image ou un fichier versionné.

```sh
docker build --secret id=github_packages_credentials,env=GITHUB_PACKAGES_CREDENTIALS .
```
