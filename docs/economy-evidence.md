# Catalogue et écritures de portefeuille

La migration `20261224133617_RewardContext` conserve le catalogue et les mouvements de portefeuille dans `reward_context_evidence`. Cette table sert aussi d’outbox. Le producteur utilise `typed_context`, champ Protobuf 41 de Leaderboard.Contracts. Le lecteur conserve le champ 39 pour les messages historiques. Ces événements ne nécessitent ni donjon ni héros de référence.

## R09 · Catalogue d’objets

Le premier instantané couvre les définitions présentes à la migration ou ajoutées par l’initialisation du catalogue. Un changement effectif produit une version au commit. Si une attribution ou une capture utilise un catalogue en cours de modification, Reward publie la version observée au moment de ce fait. Une initialisation identique et une modification annulée laissent la version intacte.

- `version` est une chaîne numérique croissante. La version 1 des anciens faits d’inventaire reste réservée aux événements sans dénominateur vérifié. Les instantanés commencent à 2. `valid_from` est la date UTC de publication métier. La version suivante ferme la précédente.
- `items` est ordonné selon `item_definition_id`. Chaque entrée contient les `class_codes` admis en minuscules, `rarity`, `rarity_order`, `category`, `level_required`, `effect_codes`, le détail `effects` et `accessible`. Un tableau de classes vide admet toutes les classes. Le nombre le plus élevé de `rarity_order` représente la rareté la plus élevée.
- `accessible` indique l’existence d’un tirage à poids positif dans les tables de monstre, boss ou coffre à étage renseigné. Une définition accessible jamais obtenue participe au dénominateur. Une fiole uniquement rechargée à l’entrée du donjon en reste exclue.
- R02, R06, R07 et R08 figent la référence numérique `catalog_version` au moment de l’écriture. R08 donne également le `class_code` fourni à l’entrée. Pour calculer la meilleure rareté portée, considérer les emplacements occupés de R08 et les équipements effectivement ajoutés de R06.

## R11 · Registre privé

Chaque portefeuille appartient à un joueur. Conserver son identifiant, même lorsque ce joueur possède plusieurs portefeuilles. Aucun flux de gameplay ne distribue encore d’or. La migration effectue une observation initiale par portefeuille existant. Les nouveaux portefeuilles ont une première ligne au moment de leur création. Les écritures antérieures à la migration ne deviennent jamais des gains rétroactifs.

Chaque R11 indique `wallet_id`, `owner_kind=player`, `owner_id`, `transaction_id`, `ledger_seq`, `currency=gold`, `scale=2`, `kind`, `status=posted`, `delta_minor`, `balance_after_minor`, `held_after_minor` et `transaction_source`. Les champs `source_id` et `reversal_of` sont présents si applicables. Depuis le lot E, `origin_kind` distingue la cause métier d’un crédit de sa nature comptable `transaction_source`. L’écrivain peut également fournir `hero_id`, `run_id` et `combat_id` quand l’attribution est connue. Aucune valeur n’est déduite d’une clé ou d’un montant. Une origine absente reste inconnue. L’enveloppe conserve `correlation_id=wallet_id` et le même `transaction_id` que le fait. La séquence commence à 1 par portefeuille et impose l’ordre, y compris si RabbitMQ relivre dans le désordre.

| Opération | Valeur de `kind` | Effet |
| --- | --- | --- |
| Ouverture | `opening` | Solde brut et réservations `HELD` observés, delta nul |
| Réservation | `hold` | Hausse du montant réservé, delta nul |
| Libération ou capture | `release` | Baisse du montant réservé, delta nul |
| Crédit | `credit` | Delta positif |
| Débit final | `debit` | Delta négatif |
| Compensation | `reversal` | Montant opposé et identifiant de l’écriture compensée |

L’écrivain métier met à jour `wallet.balance` et ajoute sa `WalletLedgerEntry` dans une même transaction. Une capture commence par lever la réservation puis inscrit le débit. Les déclencheurs vérifient le solde à la fin de la transaction et sérialisent les séquences par portefeuille. Une clé d’opération déjà utilisée pour ce portefeuille est rejetée. La suppression d’une écriture comptabilisée est refusée. Pour corriger une écriture, ajouter une compensation unique dans le même portefeuille et indiquer son `ReversalOf`.

Le solde disponible vaut `balance_after_minor - held_after_minor`. Une valeur de 1234 en unités mineures correspond à 12,34 pièces. Le pic historique est borné à l’ouverture observée. Le journal et les soldes sont privés. Tout affichage doit restreindre les données au `owner_id` du joueur authentifié. Le transport n’inclut pas les clés d’idempotence. Reward ne publie aucune route HTTP de consultation du registre.

## R10 · Gains dérivés

Un gain de jeu exige un crédit positif de source explicite `gameplay`. Les débits de `purchase` ou `consumption` sont les dépenses définitives. Les transferts, les réservations et les sources inconnues restent hors de ces compteurs. Une compensation se rapproche par `reversal_of`. Une ancienne écriture sans source vérifiable reste `unknown`. La transaction du registre est la clé unique du gain. Aucun deuxième événement `GoldEarned` n’est émis.

Voir [le déploiement et le contrôle de l’outbox](deployment-configuration.md#catalogue-et-portefeuilles).
