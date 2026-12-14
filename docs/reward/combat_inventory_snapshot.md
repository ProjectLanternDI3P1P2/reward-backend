# Inventaire de combat Rewards

`reward_combat_v1.proto` ajoute `RewardCombatService`. Combat fournit les UUID `hero_id` et `run_id` ? chaque appel. Au premier snapshot, Rewards copie les piles et les slots permanents dans une session du run, puis lit cette session pour les snapshots suivants. Une session ferm?e produit `FAILED_PRECONDITION`. Un h?ros dont l?inventaire est absent produit `NOT_FOUND`.

Les deux RPC prennent le m?me verrou PostgreSQL sur l?inventaire du h?ros dans leur transaction MediatR. La transaction utilise `READ COMMITTED` pour voir la session cr??e par un appel concurrent apr?s l?attente du verrou. Chaque agr?gat est lu dans une seule requ?te SQL pour obtenir ensemble les piles, slots et donn?es de catalogue. Les index uniques existants prot?gent la paire inventaire/run et la relation snapshot/session. Les snapshots conservent les UUID des instances d?origine sans bloquer leur suppression dans l?inventaire permanent. Apr?s suppression d?une instance r?f?renc?e, un retour ? l?ancien sch?ma exige de traiter les r?f?rences historiques avant de r?tablir les cl?s ?trang?res.

`active_weapon` est pr?sent lorsque le slot `RIGHT_HAND` contient une arme. `base_damage` est le d?g?t brut du catalogue, avec z?ro par d?faut pour les objets sans valeur configur?e, y compris les armes ant?rieures ? la migration. Les modificateurs Combat acceptent `ATTACK`, `DEFENSE`, `SPEED`, `FLAT` et `PERCENT`. Les autres cha?nes de catalogue sont ignor?es par ce contrat. `value` est un `double` de transport pour une valeur d?cimale du catalogue. `PERCENT` utilise les points de pourcentage (10 = +10 %). L?arme ? deux mains appara?t une fois. Les modificateurs du reste de l??quipement portent les identifiants de leur objet.

Le snapshot renvoie les potions et fioles disponibles dont la quantit? est positive. `ConsumeCombatConsumable` prend le `run_item_id` et une cl? d?idempotence globale d?au plus 200 caract?res. La consommation d?bite uniquement la pile du run. Un rejeu identique renvoie la quantit? apr?s l?op?ration initiale, y compris apr?s ?puisement ou fermeture du run. R?utiliser la cl? pour une autre session ou pile produit `FAILED_PRECONDITION`. Combat applique les effets et calcule les statistiques et d?g?ts finaux.

Le client Player actuel v?rifie la participation ? partir d?un identifiant utilisateur externe. Il ne r?sout pas la participation par h?ros, donc le couple h?ros/run doit provenir d?un appelant serveur de confiance. La synchronisation de fin de run vers l?inventaire permanent, le cycle de vie des sessions et les changements d??quipement pendant le run restent hors p?rim?tre.

## Fixture de d?veloppement

| Donn?e | UUID |
| --- | --- |
| H?ros | `cb000000-0000-4000-8000-000000000001` |
| Run ? transmettre au premier appel | `cb000000-0000-4000-8000-000000000002` |
| Instance de l?arme | `cb000000-0000-4000-8000-000000000003` |
| Instance permanente de la potion | `cb000000-0000-4000-8000-000000000004` |
| Arme catalogue | `cb000000-0000-4000-8000-000000000005` |
| Potion catalogue | `cb000000-0000-4000-8000-000000000006` |

L?arme de la fixture poss?de 20 d?g?ts bruts, +3 ATTACK FLAT et +10 % ATTACK PERCENT. La potion poss?de deux unit?s. Le premier snapshot cr?e leurs ?tats de run et retourne l?UUID de pile ? utiliser pour la consommation.
