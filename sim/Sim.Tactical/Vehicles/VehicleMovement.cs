using System;
using System.IO;
using Core.Data;
using Core.Math;
using Core.Sim;
using Sim.Tactical.Map;
using Sim.Tactical.Props;
using Sim.Tactical.Units;

namespace Sim.Tactical.Vehicles
{
    /// <summary>
    /// Mouvement des véhicules (T-S5-05) : modèle cinématique sans moteur physique, règles dans <see cref="MobilityRules"/>.
    /// Indices partagés avec <see cref="VehicleDamage"/> (un véhicule y est ajouté, puis posé ici par <see cref="Place"/>).
    /// <para>
    /// Pilotage vers la destination : cap limité à la vitesse de rotation du train de roulement ; rayon de braquage nul
    /// (chenilles) : pivot sur place, à l'arrêt tant que l'écart de cap dépasse <see cref="MobilityRules.PivotAbove"/> ; rayon
    /// non nul (roues, semi-chenillé) : vitesse de lacet au plus v / rayon (jamais de rotation à l'arrêt), vitesse gardée au
    /// moins à <see cref="MobilityRules.CrawlFraction"/> en virage, et une destination à l'intérieur du cercle de braquage du
    /// côté où il faudrait tourner fait rouler droit jusqu'à en sortir (piège du sprint : jamais de tour sur place sans fin).
    /// Vitesse cible = vitesse de route ou de tout terrain × sol × pente × cos(écart), bornée pour s'arrêter à la destination ;
    /// approchée à l'accélération du rapport puissance-masse (masse remorquée comprise) ou au freinage du train.
    /// </para>
    /// <para>
    /// Avance : trois sondes à l'avant de la coque (coins et milieu) ; une cellule hors carte, de sol infranchissable ou
    /// d'obstacle au passage arrête le véhicule (compteur <see cref="BlockedTicksOf"/>). Avant ce contrôle, un véhicule d'au
    /// moins <see cref="MobilityRules.CrushMinMassTonnes"/> écrase les décors écrasables des cellules sondées (détruits, zones
    /// marquées puis calques dérivés recalculés). Carburant consommé au mètre selon le sol de départ ; réservoir vide : arrêt.
    /// Sol embourbant : risque proportionnel à la distance (flux <c>mouvement</c>), immobilisé <see cref="MobilityRules.BogStuckTicks"/>.
    /// Pièce tractée (sans moteur) : poussée à bras si son équipage est en place, sans carburant ni écrasement ; attelée
    /// (<see cref="VehicleDamage.TowerOf"/>), elle suit au bout de la barre, derrière l'arrière du tracteur.
    /// </para>
    /// <para>
    /// Marche arrière (T-S5-08, <see cref="SetReverse"/>) : l'arrière mène vers la destination, à la vitesse plafonnée
    /// donnée, mêmes règles de rotation (sans dégagement en ligne droite) ; les sondes passent à l'arrière. Orientation sur
    /// place (<see cref="Face"/>) : à l'arrêt et sans destination, un véhicule à rayon de braquage nul pivote vers le cap
    /// demandé, puis l'oublie ; ignorée pour les roues et le semi-chenillé (pas de rotation à l'arrêt).
    /// </para>
    /// <para>
    /// Ordre d'un tick, fixe : 1) masses remorquées ; 2) chaque véhicule posé et non attelé, par indice croissant (tirages
    /// d'embourbement dans cet ordre) ; 3) chaque véhicule attelé, par indice croissant. Aucune allocation par tick.
    /// </para>
    /// </summary>
    public sealed class VehicleMovement
    {
        private const int BucketShift = 3;
        private const int MaxBlockedTicks = 65535;
        private const int RecordSize = 1 + 16 + 8 + 8 + 1 + 16 + 8 + 4 + 4 + 1 + 1 + 8 + 1 + 8;

        private static readonly Fix KmhToMps = Fix.FromRatio(10, 36);
        private static readonly Fix Thousand = (Fix)1000;
        private static readonly Fix Tps = (Fix)SoldierMovement.TicksPerSecond;

        private readonly DataRegistry<VehicleDefinition> _vehicles;
        private readonly MobilityRules _rules;
        private readonly VehicleDamage _damage;
        private readonly TacticalMap _map;
        private readonly DerivedLayers _layers;
        private readonly PropLayer _props;

        private readonly Fix[] _halfLength;
        private readonly Fix[] _halfWidth;
        private readonly Fix[] _roadSpeed;
        private readonly Fix[] _offroadSpeed;

        private readonly bool[] _placed;
        private readonly FVec2[] _position;
        private readonly Fix[] _yaw;
        private readonly Fix[] _speed;
        private readonly bool[] _hasDestination;
        private readonly FVec2[] _destination;
        private readonly Fix[] _fuel;
        private readonly int[] _bogTicks;
        private readonly int[] _blocked;
        private readonly bool[] _escaping;
        private readonly bool[] _reverse;
        private readonly Fix[] _reverseCap;
        private readonly bool[] _hasFacing;
        private readonly Fix[] _facing;
        private readonly Fix[] _towedMass;

        private readonly int _bucketsX;
        private readonly int[] _bucketHead;
        private readonly int[] _bucketNext;

        /// <param name="props">Décors à écraser et à heurter (déjà comptés dans <paramref name="layers"/>), ou <c>null</c> ; ceux posés après la construction sont ignorés.</param>
        public VehicleMovement(DataRegistry<VehicleDefinition> vehicles, DataRegistry<VehicleGeometry> geometries, MobilityRules rules,
            VehicleDamage damage, TacticalMap map, DerivedLayers layers, PropLayer props)
        {
            _vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _damage = damage ?? throw new ArgumentNullException(nameof(damage));
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _layers = layers ?? throw new ArgumentNullException(nameof(layers));
            if (geometries == null)
            {
                throw new ArgumentNullException(nameof(geometries));
            }
            _props = props;

            int types = vehicles.Count;
            _halfLength = new Fix[types];
            _halfWidth = new Fix[types];
            _roadSpeed = new Fix[types];
            _offroadSpeed = new Fix[types];
            var hasGeometry = new bool[types];
            Fix half = Fix.FromRatio(1, 2);
            for (int g = 0; g < geometries.Count; g++)
            {
                int t = vehicles.IndexOf(geometries[g].VehicleId);
                hasGeometry[t] = true;
                _halfLength[t] = geometries[g].HullSize.X * half;
                _halfWidth[t] = geometries[g].HullSize.Y * half;
            }
            for (int t = 0; t < types; t++)
            {
                if (!hasGeometry[t])
                {
                    throw new ArgumentException($"véhicule « {vehicles.IdAt(t)} » sans géométrie", nameof(geometries));
                }
                _roadSpeed[t] = vehicles[t].RoadSpeedKmh * KmhToMps;
                _offroadSpeed[t] = vehicles[t].OffroadSpeedKmh * KmhToMps;
            }

            int capacity = damage.Capacity;
            _placed = new bool[capacity];
            _position = new FVec2[capacity];
            _yaw = new Fix[capacity];
            _speed = new Fix[capacity];
            _hasDestination = new bool[capacity];
            _destination = new FVec2[capacity];
            _fuel = new Fix[capacity];
            _bogTicks = new int[capacity];
            _blocked = new int[capacity];
            _escaping = new bool[capacity];
            _reverse = new bool[capacity];
            _reverseCap = new Fix[capacity];
            _hasFacing = new bool[capacity];
            _facing = new Fix[capacity];
            _towedMass = new Fix[capacity];

            _bucketsX = (map.Width + (1 << BucketShift) - 1) >> BucketShift;
            int bucketsY = (map.Height + (1 << BucketShift) - 1) >> BucketShift;
            _bucketHead = new int[_bucketsX * bucketsY];
            _bucketHead.AsSpan().Fill(-1);
            _bucketNext = new int[props == null ? 0 : props.Count];
            for (int p = _bucketNext.Length - 1; p >= 0; p--)
            {
                FVec2 at = props.PositionOf(p);
                int x = (int)Fix.Floor(at.X), y = (int)Fix.Floor(at.Y);
                if (!map.InBounds(x, y))
                {
                    _bucketNext[p] = -1;
                    continue;
                }
                int b = ((y >> BucketShift) * _bucketsX) + (x >> BucketShift);
                _bucketNext[p] = _bucketHead[b];
                _bucketHead[b] = p;
            }
        }

        /// <summary>Pose le véhicule <paramref name="vehicle"/> (déjà ajouté à <see cref="VehicleDamage"/>) à l'arrêt, plein fait, sans destination.</summary>
        public void Place(int vehicle, FVec2 position, Fix yaw)
        {
            CheckAdded(vehicle);
            if (!_map.InBounds((int)Fix.Floor(position.X), (int)Fix.Floor(position.Y)))
            {
                throw new ArgumentOutOfRangeException(nameof(position), "hors de la carte");
            }
            _placed[vehicle] = true;
            _position[vehicle] = position;
            _yaw[vehicle] = Wrap(yaw);
            _speed[vehicle] = Fix.Zero;
            _hasDestination[vehicle] = false;
            _fuel[vehicle] = _rules.FuelCapacityLitres(_damage.TypeOf(vehicle));
            _bogTicks[vehicle] = 0;
            _blocked[vehicle] = 0;
            _escaping[vehicle] = false;
            _reverse[vehicle] = false;
            _hasFacing[vehicle] = false;
        }

        public void SetDestination(int vehicle, FVec2 destination)
        {
            CheckPlaced(vehicle);
            _hasDestination[vehicle] = true;
            _destination[vehicle] = destination;
            _escaping[vehicle] = false;
            _reverse[vehicle] = false;
            _hasFacing[vehicle] = false;
        }

        /// <summary>Destination en marche arrière, à <paramref name="maxSpeed"/> m/s au plus (T-S5-08).</summary>
        public void SetReverse(int vehicle, FVec2 destination, Fix maxSpeed)
        {
            SetDestination(vehicle, destination);
            _reverse[vehicle] = true;
            _reverseCap[vehicle] = Fix.Max(Fix.Zero, maxSpeed);
        }

        /// <summary>Oublie la destination et pivote sur place vers le cap <paramref name="yaw"/> (rayon de braquage nul seulement, T-S5-08).</summary>
        public void Face(int vehicle, Fix yaw)
        {
            CheckPlaced(vehicle);
            _hasDestination[vehicle] = false;
            _hasFacing[vehicle] = true;
            _facing[vehicle] = Wrap(yaw);
        }

        /// <summary>Oublie la destination : le véhicule freine jusqu'à l'arrêt.</summary>
        public void Stop(int vehicle)
        {
            _hasDestination[CheckPlaced(vehicle)] = false;
            _hasFacing[vehicle] = false;
        }

        /// <summary>Vrai si la destination courante se gagne en marche arrière.</summary>
        public bool IsReversing(int vehicle) => _reverse[CheckAdded(vehicle)] && _hasDestination[vehicle];

        /// <summary>Vrai tant qu'une orientation sur place est en cours.</summary>
        public bool HasFacing(int vehicle) => _hasFacing[CheckAdded(vehicle)];

        /// <summary>Fixe le carburant, borné à [0, contenance], en litres.</summary>
        public void SetFuel(int vehicle, Fix litres) =>
            _fuel[CheckPlaced(vehicle)] = Fix.Max(Fix.Zero, Fix.Min(litres, _rules.FuelCapacityLitres(_damage.TypeOf(vehicle))));

        public bool IsPlaced(int vehicle) => _placed[CheckAdded(vehicle)];

        public FVec2 PositionOf(int vehicle) => _position[CheckAdded(vehicle)];

        /// <summary>Cap de la coque, en radians dans (−π, π] ; avant = (cos, sin).</summary>
        public Fix YawOf(int vehicle) => _yaw[CheckAdded(vehicle)];

        /// <summary>Vitesse, en m/s (jamais négative ; en marche arrière, le sens vient de <see cref="IsReversing"/>).</summary>
        public Fix SpeedOf(int vehicle) => _speed[CheckAdded(vehicle)];

        public bool HasDestination(int vehicle) => _hasDestination[CheckAdded(vehicle)];

        /// <summary>Carburant restant, en litres (0 pour une pièce tractée).</summary>
        public Fix FuelOf(int vehicle) => _fuel[CheckAdded(vehicle)];

        /// <summary>Vrai si un véhicule à moteur n'a plus de carburant.</summary>
        public bool IsOutOfFuel(int vehicle) => _vehicles[_damage.TypeOf(vehicle)].HasEngine && _fuel[vehicle] == Fix.Zero;

        public bool IsBogged(int vehicle) => _bogTicks[CheckAdded(vehicle)] > 0;

        /// <summary>Ticks consécutifs d'avance refusée par un obstacle.</summary>
        public int BlockedTicksOf(int vehicle) => _blocked[CheckAdded(vehicle)];

        /// <summary>Pose pour la géométrie et le tir : sol sous le centre (hauteur de la cellule), cap de coque, tourelle droite.</summary>
        public VehiclePose PoseOf(int vehicle)
        {
            FVec2 p = _position[CheckAdded(vehicle)];
            int height = _map.GetHeight((int)Fix.Floor(p.X), (int)Fix.Floor(p.Y));
            return new VehiclePose(new FVec3(p.X, p.Y, (Fix)height / (Fix)100), _yaw[vehicle], Fix.Zero);
        }

        /// <summary>Avance d'un tick ; <paramref name="rng"/> : flux <c>mouvement</c> (embourbement). Ordre : voir la classe.</summary>
        public void Step(Pcg32 rng)
        {
            if (rng == null)
            {
                throw new ArgumentNullException(nameof(rng));
            }
            int count = _damage.Count;
            for (int v = 0; v < count; v++)
            {
                _towedMass[v] = Fix.Zero;
            }
            for (int v = 0; v < count; v++)
            {
                int tower = _damage.TowerOf(v);
                if (tower >= 0 && _placed[v])
                {
                    _towedMass[tower] += _vehicles[_damage.TypeOf(v)].MassTonnes;
                }
            }
            for (int v = 0; v < count; v++)
            {
                if (_placed[v] && _damage.TowerOf(v) < 0)
                {
                    Drive(v, rng);
                }
            }
            for (int v = 0; v < count; v++)
            {
                int tower = _damage.TowerOf(v);
                if (_placed[v] && tower >= 0 && _placed[tower])
                {
                    Trail(v, tower);
                }
            }
        }

        private void Drive(int v, Pcg32 rng)
        {
            int type = _damage.TypeOf(v);
            VehicleDefinition def = _vehicles[type];
            Mobility mobility = def.Mobility;
            bool hand = !def.HasEngine;
            if (_bogTicks[v] > 0)
            {
                _bogTicks[v]--;
                _speed[v] = Fix.Zero;
                return;
            }
            FVec2 pos = _position[v];
            int cx = (int)Fix.Floor(pos.X), cy = (int)Fix.Floor(pos.Y);
            GroundType ground = _map.GetGround(cx, cy);
            bool offroad = _rules.IsOffroad(ground);
            bool canMove = hand ? _damage.ConditionOf(v) == VehicleCondition.Crewed : !_damage.IsImmobilized(v) && _fuel[v] > Fix.Zero;

            Fix powerToWeight = hand ? Fix.Zero : def.EnginePowerHp / (def.MassTonnes + _towedMass[v]);
            Fix climb = hand ? _rules.MaxClimbPercent : Fix.Min(_rules.MaxClimbPercent, _rules.ClimbPercentPerHpPerTonne * powerToWeight);
            Fix slope = (Fix)_layers.SlopeAt(cx, cy);
            Fix slopeFactor = climb > Fix.Zero ? Fix.Max(_rules.MinSlopeFactor, Fix.One - (slope / climb)) : _rules.MinSlopeFactor;
            if (slope == Fix.Zero)
            {
                slopeFactor = Fix.One;
            }
            Fix top = (offroad ? _offroadSpeed[type] : _roadSpeed[type]) * _rules.GroundMultiplier(mobility, ground) * slopeFactor;
            Fix accel = hand ? _rules.HandAcceleration : Fix.Min(_rules.MaxAcceleration, _rules.AccelerationPerHpPerTonne * powerToWeight);
            Fix braking = _rules.Braking(mobility);

            Fix target = Fix.Zero;
            Fix yawStep = Fix.Zero;
            if (_hasDestination[v] && canMove)
            {
                Steer(v, mobility, top, braking, ref target, ref yawStep);
            }
            else if (_hasFacing[v])
            {
                Fix error = Wrap(_facing[v] - _yaw[v]);
                if (!canMove || _rules.TurnRadius(mobility) != Fix.Zero || error == Fix.Zero)
                {
                    _hasFacing[v] = false;
                }
                else if (_speed[v] == Fix.Zero)
                {
                    yawStep = Clamp(error, _rules.TurnRate(mobility) / Tps);
                }
            }
            Fix speed = _speed[v];
            speed = speed < target ? Fix.Min(target, speed + (accel / Tps)) : Fix.Max(target, speed - (braking / Tps));
            Fix yaw = Wrap(_yaw[v] + yawStep);
            _yaw[v] = yaw;
            _speed[v] = speed;
            if (speed == Fix.Zero)
            {
                return;
            }

            Fix step = speed / Tps;
            var forward = new FVec2(FixMath.Cos(yaw), FixMath.Sin(yaw));
            if (_reverse[v])
            {
                forward = -forward;
            }
            FVec2 next = pos + (forward * step);
            if (Obstructed(type, next, forward, !hand && def.MassTonnes >= _rules.CrushMinMassTonnes))
            {
                _speed[v] = Fix.Zero;
                if (_blocked[v] < MaxBlockedTicks)
                {
                    _blocked[v]++;
                }
                return;
            }
            _blocked[v] = 0;
            _position[v] = next;
            if (!hand)
            {
                _fuel[v] = Fix.Max(Fix.Zero, _fuel[v] - (step * _rules.FuelLitresPerKm(type, offroad) / Thousand));
            }
            GroundType arrived = _map.GetGround((int)Fix.Floor(next.X), (int)Fix.Floor(next.Y));
            Fix bogPer100 = _rules.BogChancePer100M(mobility);
            if (_rules.IsBogGround(arrived) && bogPer100 > Fix.Zero && rng.NextFix() < bogPer100 * step / (Fix)100)
            {
                _bogTicks[v] = _rules.BogStuckTicks;
                _speed[v] = Fix.Zero;
            }
        }

        private void Steer(int v, Mobility mobility, Fix top, Fix braking, ref Fix target, ref Fix yawStep)
        {
            FVec2 pos = _position[v];
            FVec2 toward = _destination[v] - pos;
            Fix arrival = _rules.ArrivalMetres;
            Fix distSq = toward.LengthSquared;
            if (distSq <= arrival * arrival)
            {
                _hasDestination[v] = false;
                _escaping[v] = false;
                _reverse[v] = false;
                return;
            }
            Fix yaw = _yaw[v];
            bool reverse = _reverse[v];
            Fix error = Wrap(FixMath.Atan2(toward.Y, toward.X) - (reverse ? yaw + Fix.Pi : yaw));
            Fix radius = _rules.TurnRadius(mobility);
            Fix rate = _rules.TurnRate(mobility) / Tps;
            Fix cos = FixMath.Cos(error);
            if (reverse)
            {
                // Marche arrière : l'arrière mène ; même lacet (tourner l'arrière de δ tourne la coque de δ), pas de dégagement.
                top = Fix.Min(top, _reverseCap[v]);
                yawStep = Clamp(error, radius == Fix.Zero ? rate : Fix.Min(rate, _speed[v] / radius / Tps));
                bool pivot = radius == Fix.Zero && Fix.Abs(error) > _rules.PivotAbove;
                target = pivot ? Fix.Zero : Fix.Max(radius == Fix.Zero ? Fix.Zero : top * _rules.CrawlFraction, top * Fix.Max(Fix.Zero, cos));
            }
            else if (radius == Fix.Zero)
            {
                yawStep = Clamp(error, rate);
                target = Fix.Abs(error) > _rules.PivotAbove ? Fix.Zero : top * Fix.Max(Fix.Zero, cos);
            }
            else
            {
                // Cercle de virage effectif (rayon de braquage, ou vitesse / vitesse de rotation s'il est plus grand) du côté où
                // il faudrait tourner : une destination dedans est hors d'atteinte en tournant. Le véhicule passe alors en
                // dégagement (ligne droite) et n'en sort qu'une fois la destination à plus de la marge × ce rayon du centre
                // (hystérésis) : il tourne ensuite sur un cercle qui la laisse dehors, et n'orbite jamais autour.
                Fix crawl = top * _rules.CrawlFraction;
                Fix effective = Fix.Max(radius, Fix.Max(_speed[v], crawl) / _rules.TurnRate(mobility));
                Fix side = error < Fix.Zero ? -effective : effective;
                var center = new FVec2(pos.X - (FixMath.Sin(yaw) * side), pos.Y + (FixMath.Cos(yaw) * side));
                Fix reach = _escaping[v] ? effective * _rules.TurnCircleMargin : effective;
                _escaping[v] = FVec2.DistanceSquared(_destination[v], center) < reach * reach;
                Fix maxTurn = Fix.Min(rate, _speed[v] / radius / Tps);
                yawStep = _escaping[v] ? Fix.Zero : Clamp(error, maxTurn);
                target = Fix.Abs(error) > _rules.PivotAbove ? crawl : Fix.Max(crawl, top * cos);
            }
            Fix stopping = FixMath.Sqrt((Fix)2 * braking * FixMath.Sqrt(distSq));
            target = Fix.Min(target, stopping);
        }

        private void Trail(int v, int tower)
        {
            int towerType = _damage.TypeOf(tower);
            Fix towerYaw = _yaw[tower];
            var towerForward = new FVec2(FixMath.Cos(towerYaw), FixMath.Sin(towerYaw));
            FVec2 hitch = _position[tower] - (towerForward * _halfLength[towerType]);
            FVec2 away = _position[v] - hitch;
            Fix length = away.Length;
            FVec2 direction = length > Fix.Zero ? away / length : -towerForward;
            _position[v] = hitch + (direction * (_halfLength[_damage.TypeOf(v)] + _rules.TowBarMetres));
            _yaw[v] = FixMath.Atan2(-direction.Y, -direction.X);
            _speed[v] = _speed[tower];
            _hasDestination[v] = false;
        }

        /// <summary>Vrai si une sonde avant tombe hors carte, sur un sol infranchissable ou un obstacle (après écrasement).</summary>
        private bool Obstructed(int type, FVec2 next, FVec2 forward, bool canCrush)
        {
            FVec2 front = next + (forward * _halfLength[type]);
            FVec2 across = new FVec2(-forward.Y, forward.X) * _halfWidth[type];
            Mobility mobility = _vehicles[type].Mobility;
            bool crushed = false;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    FVec2 probe = k == 0 ? front : k < 0 ? front - across : front + across;
                    int x = (int)Fix.Floor(probe.X), y = (int)Fix.Floor(probe.Y);
                    if (!_map.InBounds(x, y) || _rules.GroundMultiplier(mobility, _map.GetGround(x, y)) == Fix.Zero)
                    {
                        return true;
                    }
                    if (pass == 0)
                    {
                        if (canCrush && _props != null && (_layers.BlockersAt(x, y) != BlockerFlags.None || _layers.CoverAt(x, y) != CoverLevel.None))
                        {
                            crushed |= Crush(x, y);
                        }
                    }
                    else if ((_layers.BlockersAt(x, y) & BlockerFlags.Movement) != 0)
                    {
                        return true;
                    }
                }
                if (pass == 0 && crushed)
                {
                    _layers.RecomputeDirty();
                }
            }
            return false;
        }

        private bool Crush(int x, int y)
        {
            bool any = false;
            for (int p = _bucketHead[((y >> BucketShift) * _bucketsX) + (x >> BucketShift)]; p >= 0; p = _bucketNext[p])
            {
                FVec2 at = _props.PositionOf(p);
                if ((int)Fix.Floor(at.X) != x || (int)Fix.Floor(at.Y) != y || _props.IsDestroyed(p))
                {
                    continue;
                }
                PropDefinition def = _props.DefinitionOf(p);
                if (def.HitPoints <= _rules.CrushMaxHitPoints && def.HeightCm <= _rules.CrushMaxHeightCm)
                {
                    _props.ApplyDamage(p, _props.HitPointsOf(p));
                    _layers.MarkPropDirty(p);
                    any = true;
                }
            }
            return any;
        }

        /// <summary>Écrit l'état de chaque véhicule ajouté, dans l'ordre des indices.</summary>
        public void WriteHash(StateHasher hasher)
        {
            int count = _damage.Count;
            hasher.Write(count);
            for (int v = 0; v < count; v++)
            {
                hasher.Write(_placed[v]);
                hasher.Write(_position[v].X);
                hasher.Write(_position[v].Y);
                hasher.Write(_yaw[v]);
                hasher.Write(_speed[v]);
                hasher.Write(_hasDestination[v]);
                hasher.Write(_destination[v].X);
                hasher.Write(_destination[v].Y);
                hasher.Write(_fuel[v]);
                hasher.Write(_bogTicks[v]);
                hasher.Write(_blocked[v]);
                hasher.Write(_escaping[v]);
                hasher.Write(_reverse[v]);
                hasher.Write(_reverseCap[v]);
                hasher.Write(_hasFacing[v]);
                hasher.Write(_facing[v]);
            }
        }

        /// <summary>Écrit l'état de chaque véhicule, dans l'ordre que relit <see cref="Load"/>.</summary>
        public void Save(SnapshotWriter writer)
        {
            int count = _damage.Count;
            writer.WriteCount(count);
            for (int v = 0; v < count; v++)
            {
                writer.WriteBool(_placed[v]);
                writer.WriteFix(_position[v].X);
                writer.WriteFix(_position[v].Y);
                writer.WriteFix(_yaw[v]);
                writer.WriteFix(_speed[v]);
                writer.WriteBool(_hasDestination[v]);
                writer.WriteFix(_destination[v].X);
                writer.WriteFix(_destination[v].Y);
                writer.WriteFix(_fuel[v]);
                writer.WriteInt32(_bogTicks[v]);
                writer.WriteInt32(_blocked[v]);
                writer.WriteBool(_escaping[v]);
                writer.WriteBool(_reverse[v]);
                writer.WriteFix(_reverseCap[v]);
                writer.WriteBool(_hasFacing[v]);
                writer.WriteFix(_facing[v]);
            }
        }

        /// <summary>Relit ce qu'a écrit <see cref="Save"/>, après <see cref="VehicleDamage.Load"/> ; invariant violé : <see cref="InvalidDataException"/>.</summary>
        public void Load(SnapshotReader reader)
        {
            int count = reader.ReadCount(RecordSize);
            if (count != _damage.Count)
            {
                throw new InvalidDataException($"mouvement : {count} véhicules pour {_damage.Count} dans les dégâts");
            }
            for (int v = 0; v < count; v++)
            {
                _placed[v] = reader.ReadBool();
                _position[v] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _yaw[v] = reader.ReadFix();
                _speed[v] = reader.ReadFix();
                _hasDestination[v] = reader.ReadBool();
                _destination[v] = new FVec2(reader.ReadFix(), reader.ReadFix());
                _fuel[v] = reader.ReadFix();
                _bogTicks[v] = reader.ReadInt32();
                _blocked[v] = reader.ReadInt32();
                _escaping[v] = reader.ReadBool();
                _reverse[v] = reader.ReadBool();
                _reverseCap[v] = reader.ReadFix();
                _hasFacing[v] = reader.ReadBool();
                _facing[v] = reader.ReadFix();
                bool bad = _reverseCap[v] < Fix.Zero || _facing[v] <= -Fix.Pi || _facing[v] > Fix.Pi || _yaw[v] <= -Fix.Pi || _yaw[v] > Fix.Pi || _speed[v] < Fix.Zero || _fuel[v] < Fix.Zero
                    || _fuel[v] > _rules.FuelCapacityLitres(_damage.TypeOf(v)) || _bogTicks[v] < 0 || _blocked[v] < 0
                    || (_placed[v] && !_map.InBounds((int)Fix.Floor(_position[v].X), (int)Fix.Floor(_position[v].Y)));
                if (bad)
                {
                    throw new InvalidDataException($"mouvement : enregistrement {v} invalide");
                }
            }
        }

        private static Fix Clamp(Fix value, Fix limit) => value > limit ? limit : value < -limit ? -limit : value;

        private static Fix Wrap(Fix angle)
        {
            while (angle > Fix.Pi)
            {
                angle -= Fix.TwoPi;
            }
            while (angle <= -Fix.Pi)
            {
                angle += Fix.TwoPi;
            }
            return angle;
        }

        private int CheckAdded(int vehicle)
        {
            if ((uint)vehicle >= (uint)_damage.Count)
            {
                throw new ArgumentOutOfRangeException(nameof(vehicle), vehicle, "véhicule inconnu");
            }
            return vehicle;
        }

        private int CheckPlaced(int vehicle)
        {
            if (!_placed[CheckAdded(vehicle)])
            {
                throw new InvalidOperationException($"véhicule {vehicle} pas encore posé");
            }
            return vehicle;
        }
    }
}
