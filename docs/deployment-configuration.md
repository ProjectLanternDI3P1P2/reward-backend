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

### Preuves d’inventaire

Appliquer les migrations jusqu’à `20261224150837_RewardReliability` avant la première
commande de la nouvelle version. Le stockage des faits et des reçus reste
actif lorsque le transport est arrêté. Les deux options de transport sont
indépendantes et désactivées par défaut.

| Option | Exchange | Routage et file |
| --- | --- | --- |
| `RabbitMq__PublishInventoryFacts=true` | `RabbitMq__ExchangeName=rewards.events` | `rewards.evidence-batch.v1` vers Leaderboard |
| `RabbitMq__ConsumeRunClosures=true` | `dungeon.events` | `dungeon.dungeon-run-started.v1` et `dungeon.dungeon-run-ended.v1` vers `RabbitMq__RunClosureQueueName=reward.dungeon-run-ended` |

Préparer la file dédiée, son routage et sa file de rejet avant activation.
Le compte Reward lit les ouvertures et les clôtures et publie sur `rewards.events` avec les
paramètres communs. Garder `RabbitMq__Enabled=false` si le transport historique
des objets reste désactivé. Les formats sont documentés dans le
[contrat d’inventaire](inventory-evidence.md).

Le consommateur acquitte après validation et commit. Une enveloppe invalide
ou une attribution contradictoire part en rejet. Une interruption avant le
commit laisse le message à relivrer. Une publication non routée ou sans
confirmation reste en attente avec le même identifiant. Pour suivre le retard
de publication en lecture seule, exécuter la requête suivante.

```sql
SELECT count(*) AS pending, min(occurred_at) AS oldest, max(attempts) AS max_attempts
FROM inventory_evidence WHERE published_at IS NULL;
```

### Catalogue et portefeuilles

Installer les migrations jusqu’à `20261224150837_RewardReliability` et le lecteur Leaderboard
du lot E avant d’activer `RabbitMq__PublishContextFacts=true`. Ce canal indépendant
publie `rewards.item-catalog-published.v1` et `rewards.wallet-entry-posted.v1`
sur `RabbitMq__ExchangeName=rewards.events`. Vérifier que la file brute de
Leaderboard reçoit ces deux routes. Limiter l’accès à cette file et au journal
aux services autorisés à lire les soldes privés.

La valeur par défaut est `false`. Suspendre la publication conserve les faits
en attente avec leur identifiant original. Une descente de migration efface
ce journal et les métadonnées des transactions. Préférer une désactivation
du canal et sauvegarder les données avant toute descente.

Contrôler le retard sans afficher de données de portefeuille.

```sql
SELECT kind, count(*) AS pending, min(occurred_at) AS oldest, max(attempts) AS max_attempts
FROM reward_context_evidence WHERE published_at IS NULL GROUP BY kind;
```

Le [contrat R09, R11 et R10](economy-evidence.md) décrit les mesures, les versions
et les règles d’accès.

### XP de combat

Le processus de calcul et d’envoi de l’XP utilise la connexion RabbitMQ commune
et son propre interrupteur `RabbitMq__ConsumeCombatXp` (désactivé par défaut).
Le réglage `RabbitMq__Enabled` des objets peut rester désactivé.

1. Employer les paquets officiels `Dungeon.Contracts` 13.1.0-e.1 et
   `Leaderboard.Contracts` 5.1.0-e.3. Compiler Player, Dungeon et Combat
   contre `Reward.Contracts` 12.1.0-e.1. Les versions sont des préversions de
   validation. Le Dockerfile de développement attend les deux contextes
   `dungeon-contracts` et `leaderboard-contracts` à la racine de chaque dépôt.
   Déployer d’abord le lecteur Leaderboard compatible avec les anciens champs
   38 et 39 et les nouveaux champs 40 et 41.
2. Appliquer les migrations jusqu’à `RewardReliability` et vérifier la disponibilité du catalogue initial.
   Provisionner dans le même vhost les trois routes durables ci-dessous avant activation.
3. Donner au compte Reward le droit de lire sa file et d’écrire dans
   `rewards.progression`. Activer `RabbitMq__ConsumeCombatXp=true`.

| Flux | Exchange | Clé | Configuration Reward |
| --- | --- | --- | --- |
| Entrée de Dungeon | `dungeon.progression` | `dungeon.combat-resolved.v1` | `RabbitMq__CombatResolvedQueueName=reward.combat-resolved` |
| Sortie vers Progression | `rewards.progression` | `rewards.combat-xp.v1` | `RabbitMq__CombatXpExchangeName=rewards.progression` |
| Confirmation vers Combat | `rewards.progression` | `rewards.combat-confirmed.v1` | `RabbitMq__CombatXpExchangeName=rewards.progression` |

Chaque corps est un Protobuf direct. La propriété AMQP `message_id` reprend
`rewards_confirmation_id` pour la confirmation et `message_id` pour les autres flux.
Les messages invalides sont rejetés sans remise en
file. Les victoires sont acquittées après la transaction PostgreSQL. Une ligne
`combat_xp_roll` dont `published_at_utc` reste nul attend la confirmation du
broker. Vérifier la file de destination et ses liaisons en cas de retard.
Le redémarrage du processus reprend automatiquement ces envois.

### Confirmation des victoires pour Combat

Provisionner la file durable `combat.reward-confirmation` et sa liaison avant
d’activer `RabbitMq__PublishCombatConfirmations=true`. Le processus de publication lit
les décisions déjà enregistrées, même après un redémarrage. Le réglage est
désactivé par défaut et indépendant du processus d’envoi de l’XP.

Le processus de calcul enregistre une ligne par victoire dans
`combat_reward_confirmations`, dans la transaction du tirage ou de la
décision sans bénéficiaire. Un échec du tirage annule la confirmation. Si
`PublishedAt` reste nul, contrôler les liaisons et les droits du compte
Reward. Les tentatives reprennent le même identifiant et les mêmes octets.
Les tirages antérieurs à cette migration restent sans confirmation.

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


### Reprise du lot E

Avant toute activation des producteurs, valider le schéma, la topologie,
puis les deux tables de butin initialisées par `ConsumableLootSeed`.
Le traitement des victoires utilise ces tables. Une erreur de configuration
bloque la transaction entière pour permettre une nouvelle livraison.
Contrôler les lignes en attente, les files de rejet et les rapports
`reward_enemy_settlement` par partie et ennemi sans journaliser les identités
des héros. Le `combat_id` peut manquer pour un RPC historique. Attendre que
toutes les répliques de Rewards utilisent le registre commun avant de reprendre
les parties et d’activer les D04 enrichis. Une ancienne réplique pourrait
encore attribuer des objets sans consulter ce registre.
Pour suspendre les nouveaux flux, désactiver les options de publication et
conserver les journaux. Le retour à une ancienne migration peut supprimer
des faits. La migration E refuse une descente si des données incompatibles
existent. Sauvegarder puis réconcilier la base avec Leaderboard avant une
reprise. Ne jamais réinitialiser une séquence déjà diffusée.
