using Aplicacion;
using Aplicacion.Dtos;
using Aplicacion.Servicios;
using Persistencia;
using Persistencia.Entidades;

namespace Tests
{
    // Alta, cambio de participantes y baja de combates sobre repositorios en memoria (sin MySQL).
    // Personajes: Thorin (Guerrero, id 1), Merlina (Mago, id 2), Legolas (Arquero, id 3) y Aria (Asesino, id 4).
    public class CombateServiceTests
    {
        private const int ThorinId = 1;
        private const int MerlinaId = 2;
        private const int LegolasId = 3;
        private const int AriaId = 4;

        private readonly BaseEnMemoria _base = new();
        private readonly CombateService _servicio;
        private readonly TurnoService _turnos;

        public CombateServiceTests()
        {
            _base.PersonajesRepo.Agregar(CatalogoPersonajes.Nuevo("Thorin", "Guerrero"));
            _base.PersonajesRepo.Agregar(CatalogoPersonajes.Nuevo("Merlina", "Mago"));
            _base.PersonajesRepo.Agregar(CatalogoPersonajes.Nuevo("Legolas", "Arquero"));
            _base.PersonajesRepo.Agregar(CatalogoPersonajes.Nuevo("Aria", "Asesino"));

            _servicio = new CombateService(_base.CombatesRepo, _base.PersonajesRepo, _base.TurnosRepo);
            _turnos = new TurnoService(_base.TurnosRepo, _base.CombatesRepo, _base.PersonajesRepo);
        }

        private CombateDetalleRespuesta Crear(int personaje1Id, int personaje2Id)
        {
            var resultado = _servicio.Crear(new ParticipantesSolicitud(personaje1Id, personaje2Id));
            Assert.True(resultado.Exito, resultado.Mensaje);
            return resultado.Valor!;
        }

        // Combate de Thorin contra Merlina con un turno ya jugado.
        private int CombateConTurnos()
        {
            int id = Crear(ThorinId, MerlinaId).Id;
            var turno = _turnos.Ejecutar(id, new EjecutarTurnoSolicitud(ThorinId, "atacar"));
            Assert.True(turno.Exito, turno.Mensaje);
            return id;
        }

        // -----------------------------------------------------------------
        // Crear
        // -----------------------------------------------------------------

        [Fact]
        public void Crear_MismoPersonajeDosVeces_DevuelveErrorDeValidacion()
        {
            var resultado = _servicio.Crear(new ParticipantesSolicitud(ThorinId, ThorinId));

            Assert.Equal(TipoError.Validacion, resultado.Error);
            Assert.Empty(_base.Combates);
        }

        [Fact]
        public void Crear_PersonajeInexistente_DevuelveNoEncontrado()
        {
            var resultado = _servicio.Crear(new ParticipantesSolicitud(ThorinId, 99));

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Empty(_base.Combates);
        }

        [Fact]
        public void Crear_EstadoInicial_VidaCompletaRecursoInicialYEmpiezaElPersonaje1()
        {
            var combate = Crear(ThorinId, MerlinaId);

            Assert.Equal(EstadoCombate.EnCurso, combate.Estado);
            Assert.Equal(1, combate.NumeroTurno);
            Assert.Equal(ThorinId, combate.TurnoDeId);
            Assert.Null(combate.GanadorId);
            Assert.Empty(combate.Turnos);

            Assert.Equal(120, combate.Personaje1.Vida);
            Assert.Equal(combate.Personaje1.VidaMax, combate.Personaje1.Vida);
            Assert.Equal(20, combate.Personaje1.Recurso); // escudo del Guerrero

            Assert.Equal(80, combate.Personaje2.Vida);
            Assert.Equal(combate.Personaje2.VidaMax, combate.Personaje2.Vida);
            Assert.Equal(60, combate.Personaje2.Recurso); // maná del Mago
        }

        [Fact]
        public void Crear_ArqueroContraAsesino_FlechasInicialesYAsesinoSinRecurso()
        {
            var combate = Crear(LegolasId, AriaId);

            Assert.Equal(LegolasId, combate.TurnoDeId);
            Assert.Equal(12, combate.Personaje1.Recurso); // flechas del Arquero
            Assert.Null(combate.Personaje2.Recurso);
        }

        // -----------------------------------------------------------------
        // Cambiar participantes (PUT)
        // -----------------------------------------------------------------

        [Fact]
        public void ActualizarParticipantes_SinTurnos_CambiaLosParticipantes()
        {
            int id = Crear(ThorinId, MerlinaId).Id;

            var resultado = _servicio.ActualizarParticipantes(id, new ParticipantesSolicitud(LegolasId, AriaId));

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(LegolasId, resultado.Valor!.Personaje1.Id);
            Assert.Equal(AriaId, resultado.Valor.Personaje2.Id);
            var guardado = _base.CombatesRepo.ObtenerPorId(id)!;
            Assert.Equal(LegolasId, guardado.Personaje1Id);
            Assert.Equal(AriaId, guardado.Personaje2Id);
        }

        [Fact]
        public void ActualizarParticipantes_ConTurnos_DevuelveConflictoSinCambios()
        {
            int id = CombateConTurnos();
            var antes = _base.CombatesRepo.ObtenerPorId(id)!;

            var resultado = _servicio.ActualizarParticipantes(id, new ParticipantesSolicitud(LegolasId, AriaId));

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            var despues = _base.CombatesRepo.ObtenerPorId(id)!;
            Assert.Equal(antes.Personaje1Id, despues.Personaje1Id);
            Assert.Equal(antes.Personaje2Id, despues.Personaje2Id);
            Assert.Equal(antes.VidaPersonaje2, despues.VidaPersonaje2);
            Assert.Equal(antes.NumeroTurno, despues.NumeroTurno);
            Assert.Single(_base.Turnos);
        }

        // -----------------------------------------------------------------
        // Eliminar (DELETE)
        // -----------------------------------------------------------------

        [Fact]
        public void Eliminar_SinTurnos_BorraElCombate()
        {
            int id = Crear(ThorinId, MerlinaId).Id;

            var resultado = _servicio.Eliminar(id);

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Empty(_base.Combates);
        }

        [Fact]
        public void Eliminar_ConTurnos_DevuelveConflictoSinCambios()
        {
            int id = CombateConTurnos();

            var resultado = _servicio.Eliminar(id);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Single(_base.Combates);
            Assert.Single(_base.Turnos);
        }
    }
}
