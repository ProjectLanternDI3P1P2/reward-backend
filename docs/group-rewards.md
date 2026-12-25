# Récompenses d'un groupe (ADR-GLOB-015)

Un run se joue de 1 à 4 héros. Ces règles ne changent rien pour un run solo.

## Qui est éligible

Un héros est éligible à ce que son groupe gagne s'il est `Active` ou `Disconnected`. Un héros
**tombé** (`Dead`, un fantôme dans le donjon) et un héros parti (`Left`) ne partagent rien de ce qui
suit leur chute. `RewardEligibilityPolicy` est la seule source de cette règle : le butin de boss
unique (`AwardUniqueGroupReward`), le butin d'ennemi et l'XP passent par elle ou par le même état.

## Expérience

- Dungeon publie `dungeon.combat-resolved.v1` avec, pour chaque héros, `knocked_out`, et
  `party_size`, le nombre de héros avec lesquels le run a **démarré** (fantômes compris).
- Reward tire le montant d'un combat une fois (`CombatXpFormula.Draw`), puis, si le run a démarré à
  **deux héros ou plus**, retire **15 %**, arrondi à l'entier inférieur, jamais sous 1
  (`CombatXpFormula.ForParty`). Un seul héros debout dans un run de groupe paie quand même : la taille
  est celle du départ. La version de formule passe à **2** (`formula_version`).
- L'événement `rewards.combat-xp.v1` porte le montant **déjà réduit**, identique pour chaque héros
  de la liste `combat.participants`, qui ne contient plus que les héros **debout** à la fin du
  combat. Progression vérifie aussi les départs antérieurs à la fin du combat.
  Elle applique le montant tel quel aux bénéficiaires retenus.
- Si Dungeon omet `party_size`, Reward garde zéro pour signaler une taille inconnue.
  Le calcul de la réduction continue à utiliser le nombre de combattants avant
  exclusion des KO. Tout effectif initial renseigné doit être compris entre le
  nombre de combattants et quatre. Un combat gagné sans survivant ne donne aucune XP.
- Pour les statistiques de groupe, rapprocher `run_id` et `game_session_id` du
  départ de donjon. Les anciens tirages pouvaient contenir un effectif estimé.
  Un rejeu reprend les octets du premier tirage sans modifier le montant ni la liste.
  La formule 1 ne permet pas de déduire le statut KO des bénéficiaires.

## Butin d'un ennemi ou d'un boss

Avec **un seul** héros éligible : inchangé, un tirage dans la table de l'ennemi.

Avec **deux ou plus** :

1. Le butin est tiré **une seule fois** dans la table (`GrantEnemyLoot`), pas une fois par héros.
2. Chaque objet (une pile : un objet et sa quantité) va à **un** héros éligible, tiré à chances
   égales. Il n'est pas copié aux autres.
3. Si ce héros n'a pas la place, la pile passe au héros suivant qui en a. Si personne n'en a, la pile
   est perdue et le héros tiré est cité dans `full_inventory_hero_ids`.
4. Chaque héros éligible a une récompense (`Distribution: Unique`), vide s'il n'a rien reçu : un
   rejeu est répondu depuis les récompenses enregistrées, même si la table de butin a disparu.

Un coffre ne change pas : il revient au héros qui l'ouvre.


## Attribution au règlement du combat

Le D04 officiel de Dungeon identifie les ennemis vaincus. Reward valide les
identifiants, les participants et les ennemis avant de décider du traitement.

| D04 valide | Décision |
|---|---|
| Simulation explicite (`is_simulated=true`) | Acquittement sans XP, R18 ou butin, y compris pour une victoire. |
| Défaite | Aucun gain. |
| Victoire sans indicateur de simulation ou sans liste de vaincus | Traitement historique de l’XP et de R18, aucun tirage d’objet. |
| Victoire avec `is_simulated=false` explicite et vaincus | Tirage par ennemi selon sa table de monstre ou de boss, pour les héros éligibles. Sans survivant, seul R18 indique l’absence de bénéficiaires. |

Un message malformé rejoint la file de rejet, même s’il déclare une simulation.
Les attributions du D04, les lignes R02, la décision d’XP et R18 partagent une
transaction. Un échec annule ces écritures ensemble. Aucun barème d’or n’est introduit.

## Rejeu et compatibilité du RPC

Le registre `reward_enemy_settlement` réserve un tirage par couple `run_id` et
`enemy_id` pour D04 et `GrantEnemyLoot`. La première attribution validée fait
foi, même si les deux arrivées sont concurrentes. Pour chaque objet distribué,
R02 garde le `combat_id` quand il était connu lors du crédit. Une livraison
ultérieure ne réécrit pas les anciennes lignes.

Le RPC vérifie les couples héros et joueur éligibles avant de rendre un résultat
déjà obtenu. Une table, un type d’ennemi ou un identifiant de combat en conflit
avec un reçu connu entraîne un refus. Les anciennes récompenses appliquées
restent reconnues par leur partie et leur cause, même sans reçu. Elles ne
permettent pas de reconstituer une ancienne table ou un combat inconnu.

Un tirage refusé pour **sac plein est définitif** pour cet ennemi dans cette
partie. Le RPC retourne de nouveau les héros concernés, même après libération
d’une place. Aucun objet ni R02 n’est créé pour un objet perdu. Une défaite,
un groupe sans bénéficiaire, une requête invalide ou un échec technique ne
réservent aucun tirage. D04 distingue les parties qui réutilisent une carte.
Le RPC sans `combat_id` conserve sa clé historique et peut refuser la réutilisation
du même identifiant d’ennemi par un même héros dans une autre partie.
