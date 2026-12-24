# Preuves d’inventaire par héros et par donjon

Reward enregistre chaque changement confirmé dans PostgreSQL avec la transaction
de la commande. Le journal `inventory_evidence` sert aussi de file de publication.
Le message officiel `GameEventEnvelope` porte une `TypedEvidenceBatch` au champ 40.
La conversion du journal JSONB vers les types officiels a lieu à la publication.
Les anciens messages au champ 38 restent lisibles par Leaderboard.
Chaque fait nomme un héros et son joueur vérifié. Seul un R06 hors donjon
omet `run_id`. Les identifiants sont des UUID.
Une information inconnue est omise. Les zéros et les valeurs fausses sont conservés.

| Fait | Moment et données à conserver |
| --- | --- |
| R08 | À l’ouverture de l’inventaire par D01 ou par RPC, `snapshot_id`, `revision`, `effective_at`, `complete`, `allowed_slots` et `slots` décrivent les cinq emplacements. Un emplacement libre contient son seul code `slot`. Un emplacement occupé inclut `instance_id`, `definition_id`, `is_weapon` et `rarity`. Une arme à deux mains occupe deux emplacements avec la même instance. |
| R15 | Une opération par entrée, avec `refill_id`, `applied_at` et les piles `stacks`. Chaque pile donne son `item_id`, les charges `before` et `after` et son `status` parmi `refilled` et `no_space`. Elle ne crée aucun gain R02. |
| R06 | Une modification d’équipement regroupe tous les emplacements affectés dans `slots` avec `code`, `before_id` et `after_id`. Elle indique `change_id`, `equipment_seq`, `change` (`equipped` ou `unequipped`), `item_id`, `item_instance_id`, `is_weapon`, `rarity` et `catalog_version`. R05 se déduit des changements `equipped` par `change_id`. |
| R07 | Un débit réussi contient `use_id`, `use_seq`, `applied_at`, `context` (`exploration` ou `combat`), `combat_id` et `action_id` en combat, `item_id`, `item_instance_id`, `is_flask`, `quantity` (une unité), `remaining_quantity`, `catalog_version`, `effect_codes` et `effects`. Chaque effet fige `effect_code`, `value_type`, `value` et `duration_turns`. Les effets effectivement appliqués relèvent de Combat et de Dungeon. |
| R03 | Dès que Dungeon attribue l’ouverture, conservation de `generation_id`, `command_id`, `chest_id`, `reward_id`, `loot_table_id` et `floor` à partir de 1. La prévisualisation anonyme attend l’attribution de l’ouvreur. |
| R04 | Chaque résolution produit `claim_id`, `chest_id`, `reward_id`, une `revision` croissante par coffre, `status`, `reason` et `transferred_line_ids`. Un sac plein donne `refused` et `no_space` avec une liste vide. Le transfert donne `claimed` et `transferred`. Une relecture du coffre vide n’ajoute aucune ligne. |
| R02 | Chaque ligne créditée indique `grant_line_id`, `grant_seq`, `reward_id`, `item_id`, `quantity` ajoutée, `item_instance_id` pour les objets non empilables, `source_detail` (`chest`, `enemy`, `boss`), `chest_id` ou `enemy_id` quand la cause est connue, `distribution` (`individual`, `unique`, `shared_per_participant`), `rarity`, `category`, `catalog_version` et `acquisition_kind=loot`. Sur un D04 enrichi, `combat_id` lie les lignes au combat. |
| R13 | Lors du RPC de clôture ou de D02, publication par héros d’une `revision`, de `complete`, des bornes `started_at` et `ended_at`, de `initial_snapshot_id` si connu, de `exploration_use_count`, `combat_use_count`, `use_count`, `refill_count`, `grant_line_count`, `gear_change_count` et des dernières séquences `last_use_seq`, `last_grant_seq`, `last_gear_seq`. Un gain tardif produit un nouveau bilan. |

## Relecture et couverture

Les appels Dungeon transmettent `player_id` au remplissage R15 et
`opener_player_id` à la génération. Pour un débit R16, les nouveaux champs
`player_id`, `run_id`, `use_id` forment un ensemble. R17 ajoute `player_id`,
`combat_id`, `use_id` et `action_id`. Combat peut employer le même identifiant pour une action et son
unique usage. Reward conserve séparément les deux identifiants. Les deux RPC renvoient `use_id` et
`applied_at` pour un débit identifié.

Le reçu durable `inventory_use_receipts` associe la clé d’idempotence et
l’identifiant d’usage à l’acteur, à l’objet et au contexte. Un nouvel essai
renvoie le solde d’origine, les mêmes effets en exploration et la même date.
Un changement d’acteur, d’objet ou de contexte est rejeté. Une commande
ancienne sans les nouveaux champs reste acceptée. Un débit ancien sans
identifiant d’usage rend la couverture du run connu incomplète.

Chaque séquence commence à 1 par héros et donjon. Les deux contextes R07
partagent leur séquence. Le verrou de `inventory_run_evidence` sérialise les
écritures et les bilans. Le consommateur rapproche la liste finale de Dungeon
avec les joueurs connus à l’entrée pour inclure départs et KO. Une identité
inconnue empêche l’attribution. Un R08 complet et des bornes vérifiées permettent de certifier la couverture,
même si le joueur n’a pas reçu de recharge. Les changements après clôture
restent rattachés au héros hors donjon.

Dungeon envoie `OpenRunInventory` et `CloseRunInventory` avec les instants métier.
La file durable de D01 et D02 reprend les appels absents. Une ouverture retardée
après un changement d’équipement produit un R08 incomplet. Une fermeture
tardive après un équipement postérieur à sa borne invalide le bilan. Une
fermeture rejouée ne crée aucun doublon. Une nouvelle consommation après
fermeture est refusée, mais un débit déjà confirmé reste rejouable. La
recharge R15 est indépendante de cette session. Une clé de combat et un
identifiant d’usage distincts sont vérifiés sur les reçus durables.

La livraison peut se répéter et les messages peuvent arriver dans le désordre.
Le consommateur déduplique par `message_id`, retient la dernière révision et
vérifie la continuité des séquences avant de certifier un succès à zéro.
Le journal conserve les faits après publication. Il n’existe aucune reprise
rétroactive des anciens runs. La version 1 du catalogue est réservée aux
faits historiques. Le [catalogue R09](economy-evidence.md) identifie les nouvelles
versions et les rattache à R02, R06, R07 et R08 dès la première publication.

Voir les [réglages RabbitMQ](deployment-configuration.md#preuves-dinventaire).
