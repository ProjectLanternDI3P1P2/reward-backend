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

Le D04 officiel de Dungeon identifie les ennemis vaincus. Reward utilise la
table de monstre ou de boss existante pour chacun, après exclusion des héros KO.
Le statut de victoire, l’attribution des objets, les lignes R02, la décision
d’XP et R18 partagent la transaction du combat. Un échec annule ces écritures
ensemble. Un combat simulé ne distribue rien. Un ancien D04 sans liste
d’ennemis conserve son traitement XP historique.

Le registre `reward_enemy_settlement` mémorise le couple `run_id` et
`enemy_id`, y compris quand il manque de la place. Une nouvelle livraison
ne retire aucun objet à un héros et ne répète aucun tirage. Une nouvelle
partie avec la même carte produit ses propres récompenses. Le RPC historique
reste disponible pour ses consommateurs existants. Ne pas doubler une
attribution D04 par un second appel RPC. Aucun barème d’or n’est introduit.
