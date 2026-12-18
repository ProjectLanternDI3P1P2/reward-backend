# Inventaire de combat Rewards

`reward_combat_v1.proto` ajoute `RewardCombatService`. Combat fournit les UUID `hero_id` et `run_id` à chaque appel. Au premier snapshot, Rewards copie les piles et les slots permanents dans une session du run. À chaque snapshot suivant, donc à chaque combat, la session est remise à jour depuis l’inventaire permanent : quantités, états, objets gagnés, objets disparus (quantité 0) et équipement. Un `run_item_id` reste le même tant que son instance permanente est la même. Les lignes du premier snapshot sont un historique et ne changent pas. Une session fermée produit `FAILED_PRECONDITION`. Un héros dont l’inventaire est absent produit `NOT_FOUND`.

Les deux RPC prennent le même verrou PostgreSQL sur l’inventaire du héros dans leur transaction MediatR. La transaction utilise `READ COMMITTED` pour voir la session créée par un appel concurrent après l’attente du verrou. Chaque agrégat est lu dans une seule requête SQL pour obtenir ensemble les piles, slots et données du catalogue. Les index uniques protègent la paire inventaire/run et la relation snapshot/session. Les snapshots conservent les UUID des instances d’origine sans bloquer leur suppression dans l’inventaire permanent. Après suppression d’une instance référencée, un retour à l’ancien schéma exige de traiter les références historiques avant de rétablir les clés étrangères.

`active_weapon` est présent lorsque le slot `RIGHT_HAND` contient une arme. `base_damage` est le dégât brut du catalogue, avec zéro par défaut pour les objets sans valeur configurée, y compris les armes antérieures à la migration. Les modificateurs Combat acceptent les statistiques `ATTACK`, `DEFENSE` et `SPEED`, ainsi que les types `FLAT` et `PERCENT`. Rewards ignore les autres chaînes du catalogue. `value` est un `double` de transport pour une valeur décimale du catalogue. `PERCENT` utilise les points de pourcentage (10 = +10 %). L’arme à deux mains apparaît une fois. Le message `WeaponModifier` décrit les modificateurs de l’arme active et ceux des autres pièces d’équipement. Les modificateurs du reste de l’équipement portent les identifiants de leur objet.

Un snapshot persistant sans session produit `FAILED_PRECONDITION`. Les slots ne peuvent désigner qu’une pile chargée dans la même session. Le journal de consommation conserve un identifiant historique de pile pour le rejeu. La consommation verrouille d’abord l’inventaire, puis la clé de consommation avec un verrou consultatif PostgreSQL dédié.

Le snapshot renvoie les potions et fioles disponibles dont la quantité est positive. `ConsumeCombatConsumable` prend le `run_item_id` et une clé d’idempotence globale d’au plus 200 caractères. La consommation débite la pile du run et, dans la même transaction, l’instance de l’inventaire permanent, supprimée à zéro. Elle publie `rewards.inventory-item-consumed`. Une instance disparue produit `NOT_FOUND`, une instance réservée `FAILED_PRECONDITION`, sans rien consommer. Un rejeu identique renvoie la quantité après l’opération initiale, y compris après épuisement ou fermeture du run. Réutiliser la clé pour une autre session ou pile produit `FAILED_PRECONDITION`. Combat applique les effets et calcule les statistiques et dégâts finaux.

Le client Player actuel vérifie la participation à partir d’un identifiant utilisateur externe. Le couple héros/run doit donc provenir d’un appelant serveur de confiance. Le cycle de vie des sessions reste hors périmètre. Hors combat, Dungeon consomme une potion avec `RewardInventoryService.UseRunConsumable`, qui débite l’inventaire permanent ; le combat suivant en tient compte.

## Données de développement

Le catalogue, les effets, les tables de butin et leurs dégâts de base sont ajoutés au démarrage de l’API, dans tous les environnements, par `CatalogueInitializer` (seulement ce qui manque). `--migrate` applique uniquement le schéma selon l’ADR-0036. Les inventaires de test restent réservés au seed Development. `active_weapon.run_item_id` identifie la pile équipée dans le run, même lorsqu’elle n’a pas d’instance permanente.

## Fixture de développement

| Donnée | UUID |
| --- | --- |
| Héros | `cb000000-0000-4000-8000-000000000001` |
| Run à transmettre au premier appel | `cb000000-0000-4000-8000-000000000002` |
| Instance de l’arme | `cb000000-0000-4000-8000-000000000003` |
| Instance permanente de la Training potion | `cb000000-0000-4000-8000-000000000004` |
| Arme catalogue | `cb000000-0000-4000-8000-000000000005` |
| Training potion au catalogue | `cb000000-0000-4000-8000-000000000006` |

L’arme de la fixture possède 20 dégâts bruts, +3 ATTACK FLAT et +10 % ATTACK PERCENT. La Training potion possède deux unités et permet de vérifier le cas d’une liste d’effets vide. La fixture comprend aussi deux Health potions (instance `cb000000-0000-4000-8000-000000000021`) et une Strength vial (instance `cb000000-0000-4000-8000-000000000022`). Le premier snapshot crée leurs états de run et retourne l’UUID de pile à utiliser pour la consommation. Pour voir les nouvelles piles dans une base de développement où la fixture a déjà ouvert son run, transmettre un nouveau `run_id`.

## Effets des consommables

Le snapshot renvoie `effects` sur chaque consommable. La liste est vide pour les objets sans effet configuré. Rewards décrit les effets du catalogue et Combat applique les règles. `FLAT` exprime une quantité fixe. `PERCENT` utilise les points de pourcentage (25 = 25 %). Pour `RESTORE_HP`, `RESTORE_MANA` et `REGEN_HP`, le pourcentage porte sur les PV ou le mana **maximum**. Un effet dure `duration_turns` tours. Zéro indique un effet immédiat. La régénération applique la valeur indiquée **à chaque tour**.

Les noms suivent l’anglais du catalogue de développement.

| UUID catalogue | Nom | Catégorie | Rareté | Effet | Valeur | Tours | Poids dans sa rareté |
| --- | --- | --- | --- | --- | --- | --- | --- |
| `cb000000-0000-4000-8000-000000000011` | Health potion | POTION | Common | RESTORE_HP | PERCENT 25 | 0 | 4 |
| `cb000000-0000-4000-8000-000000000012` | Mana potion | POTION | Common | RESTORE_MANA | PERCENT 25 | 0 | 4 |
| `cb000000-0000-4000-8000-000000000013` | Regeneration potion | POTION | Uncommon | REGEN_HP | PERCENT 10 | 3 | 2 |
| `cb000000-0000-4000-8000-000000000014` | Strength vial | VIAL | Uncommon | BUFF_ATTACK | PERCENT 20 | 3 | 1 |
| `cb000000-0000-4000-8000-000000000015` | Protection vial | VIAL | Rare | BUFF_DEFENSE | PERCENT 20 | 3 | 1 |

Le seed de développement ajoute les cinq entrées aux coffres (étages 1 à 4, difficultés NORMAL et HARD) et aux tables MONSTER et BOSS. Pour `GrantEnemyLoot`, utiliser la table MONSTER `cb000000-0000-4000-8000-000000000031` ou BOSS `cb000000-0000-4000-8000-000000000032`. Le tirage supplémentaire garanti du boss continue à sélectionner un équipement de rareté Rare ou supérieure. Les effets rejoignent le snapshot dès lors que la pile fait partie de l’inventaire du run. Les commandes existantes d’attribution créditent l’inventaire permanent. Les gains survenus après l’ouverture d’un run rejoignent la session au snapshot du combat suivant.
