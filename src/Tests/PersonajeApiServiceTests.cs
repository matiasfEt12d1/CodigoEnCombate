using Aplicacion;
using Aplicacion.Dtos;
using Aplicacion.Servicios;
using Persistencia;
using Persistencia.Entidades;

namespace Tests
{
    // Alta, modificación, baja y combates de personajes sobre repositorios en memoria (sin MySQL).
    // Thorin (Guerrero, id 1) y Merlina (Mago, id 2) ya pelearon en el combate 1; Legolas (Arquero, id 3) no peleó.
    public class PersonajeApiServiceTests
    {
        private const int ThorinId = 1;
        private const int MerlinaId = 2;
        private const int LegolasId = 3;

        private readonly BaseEnMemoria _base = new();
        private readonly PersonajeApiService _servicio;

        public PersonajeApiServiceTests()
        {
            var thorin = CatalogoPersonajes.Nuevo("Thorin", "Guerrero");
            var merlina = CatalogoPersonajes.Nuevo("Merlina", "Mago");
            _base.PersonajesRepo.Agregar(thorin);
            _base.PersonajesRepo.Agregar(merlina);
            _base.PersonajesRepo.Agregar(CatalogoPersonajes.Nuevo("Legolas", "Arquero"));

            _base.CombatesRepo.Agregar(new CombateRegistro
            {
                Personaje1Id = thorin.Id,
                Personaje2Id = merlina.Id,
                Estado = EstadoCombate.EnCurso,
                TurnoPersonaje1 = true,
                NumeroTurno = 1,
                VidaPersonaje1 = thorin.VidaMax,
                VidaPersonaje2 = merlina.VidaMax,
                RecursoPersonaje1 = CatalogoPersonajes.RecursoInicial(thorin),
                RecursoPersonaje2 = CatalogoPersonajes.RecursoInicial(merlina)
            });

            _servicio = new PersonajeApiService(_base.PersonajesRepo, _base.CombatesRepo);
        }

        // -----------------------------------------------------------------
        // Crear
        // -----------------------------------------------------------------

        [Fact]
        public void Crear_Valido_GuardaElPersonajeConLasEstadisticasDelTipo()
        {
            var resultado = _servicio.Crear(new CrearPersonajeSolicitud("  Aria  ", "Asesino"));

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Equal(4, resultado.Valor!.Id);
            Assert.Equal("Aria", resultado.Valor.Nombre);
            Assert.Equal("Asesino", resultado.Valor.Tipo);
            Assert.Equal(85, resultado.Valor.VidaMax);
            Assert.Equal(0.30m, resultado.Valor.ProbabilidadCritico);
            Assert.Equal(4, _base.Personajes.Count);
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        public void Crear_NombreVacio_DevuelveErrorDeValidacion(string? nombre)
        {
            var resultado = _servicio.Crear(new CrearPersonajeSolicitud(nombre, "Guerrero"));

            Assert.Equal(TipoError.Validacion, resultado.Error);
            Assert.Equal(3, _base.Personajes.Count);
        }

        [Fact]
        public void Crear_NombreDeMasDe50Caracteres_DevuelveErrorDeValidacion()
        {
            var nombre = new string('x', PersonajeApiService.LargoMaximoNombre + 1);

            var resultado = _servicio.Crear(new CrearPersonajeSolicitud(nombre, "Guerrero"));

            Assert.Equal(TipoError.Validacion, resultado.Error);
            Assert.Equal(3, _base.Personajes.Count);
        }

        [Theory]
        [InlineData("Paladin")]
        [InlineData("")]
        [InlineData(null)]
        public void Crear_TipoInvalido_DevuelveErrorDeValidacion(string? tipo)
        {
            var resultado = _servicio.Crear(new CrearPersonajeSolicitud("Aria", tipo));

            Assert.Equal(TipoError.Validacion, resultado.Error);
            Assert.Equal(3, _base.Personajes.Count);
        }

        // -----------------------------------------------------------------
        // Actualizar el nombre
        // -----------------------------------------------------------------

        [Fact]
        public void ActualizarNombre_PersonajeInexistente_DevuelveNoEncontrado()
        {
            var resultado = _servicio.ActualizarNombre(99, new ActualizarPersonajeSolicitud("Nuevo"));

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
        }

        // -----------------------------------------------------------------
        // Eliminar
        // -----------------------------------------------------------------

        [Fact]
        public void Eliminar_PersonajeQueParticipoEnUnCombate_DevuelveConflictoSinBorrar()
        {
            var resultado = _servicio.Eliminar(ThorinId);

            Assert.Equal(TipoError.Conflicto, resultado.Error);
            Assert.Contains(_base.Personajes, p => p.Id == ThorinId);
        }

        [Fact]
        public void Eliminar_PersonajeInexistente_DevuelveNoEncontrado()
        {
            var resultado = _servicio.Eliminar(99);

            Assert.Equal(TipoError.NoEncontrado, resultado.Error);
            Assert.Equal(3, _base.Personajes.Count);
        }

        // -----------------------------------------------------------------
        // Combates de un personaje
        // -----------------------------------------------------------------

        [Fact]
        public void ObtenerCombates_PersonajeQueNoParticipo_DevuelveListaVacia()
        {
            var resultado = _servicio.ObtenerCombates(LegolasId);

            Assert.True(resultado.Exito, resultado.Mensaje);
            Assert.Empty(resultado.Valor!);
        }

        [Fact]
        public void ObtenerCombates_PersonajeQueParticipo_DevuelveSusCombates()
        {
            var resultado = _servicio.ObtenerCombates(MerlinaId);

            Assert.True(resultado.Exito, resultado.Mensaje);
            var combate = Assert.Single(resultado.Valor!);
            Assert.Equal("Thorin", combate.Personaje1.Nombre);
            Assert.Equal("Merlina", combate.Personaje2.Nombre);
        }
    }
}
