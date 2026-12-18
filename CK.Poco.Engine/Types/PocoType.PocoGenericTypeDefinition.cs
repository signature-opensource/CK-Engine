using CK.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace CK.Setup;

public partial class PocoType
{
    internal static PocoGenericTypeDefinition CreateGenericTypeDefinition( Type tGen )
    {
        return new PocoGenericTypeDefinition( tGen );
    }

    internal sealed class PocoGenericTypeDefinition : IPocoGenericTypeDefinition
    {
        readonly Type _type;
        readonly List<AbstractPocoType> _instances;
        readonly GenParam[] _parameters;

        sealed class GenParam : IPocoGenericParameter
        {
            readonly string _name;
            internal readonly bool _rootNotNull;
            readonly GenericParameterAttributes _attributes;

            public GenParam( Type t )
            {
                Throw.DebugAssert( t.IsGenericTypeParameter );
                _name = t.Name;
                _rootNotNull = HasNotNullConstraint( t );
                _attributes = t.GenericParameterAttributes;
            }

            // The notnull constraint: the compiler's NullableAttribute(1) on the type parameter or, without one, the
            // NullableContextAttribute(1) of its declaring types.
            static bool HasNotNullConstraint( Type p )
            {
                var a = p.CustomAttributes.FirstOrDefault( a => a.AttributeType.FullName == "System.Runtime.CompilerServices.NullableAttribute" );
                if( a != null )
                {
                    var v = a.ConstructorArguments[0].Value;
                    return (v is byte b ? b : ((IReadOnlyList<CustomAttributeTypedArgument>)v!)[0].Value is byte first ? first : 0) == 1;
                }
                for( var t = p.DeclaringType; t != null; t = t.DeclaringType )
                {
                    var c = t.CustomAttributes.FirstOrDefault( a => a.AttributeType.FullName == "System.Runtime.CompilerServices.NullableContextAttribute" );
                    if( c != null ) return c.ConstructorArguments[0].Value is byte b && b == 1;
                }
                return false;
            }

            public string Name => _name;

            public GenericParameterAttributes Attributes => _attributes;
        }

        public PocoGenericTypeDefinition( Type type )
        {
            _type = type;
            _instances = new List<AbstractPocoType>();
            var parameters = type.GetGenericArguments();
            _parameters = new GenParam[parameters.Length];
            for( int i = 0; i < parameters.Length; i++ )
            {
                _parameters[i] = new GenParam( parameters[i] );
            }
        }
        public Type Type => _type;

        public IReadOnlyList<IPocoGenericParameter> Parameters => _parameters;

        public IReadOnlyCollection<IAbstractPocoType> Instances => _instances;

        internal void AddInstance( AbstractPocoType t ) => _instances.Add( t );

        internal bool InitializeGenericInstanceArguments( IPocoTypeSystemBuilder typeSystem, IActivityMonitor monitor )
        {
            foreach( var i in _instances )
            {
                var arguments = CreateArguments( monitor, typeSystem, i.Type );
                if( arguments == null ) return false;
                i.SetGenericArguments( arguments );
            }
            return true;
        }

        internal (IPocoGenericParameter Parameter, IPocoType Type)[]? CreateArguments( IActivityMonitor monitor,
                                                                                       IPocoTypeSystemBuilder typeSystem,
                                                                                       Type instanceType )
        {
            Throw.DebugAssert( instanceType.IsInterface && instanceType.GetGenericTypeDefinition() == _type );
            bool success = true;
            var args = instanceType.GetGenericArguments();
            var arguments = new (IPocoGenericParameter Parameter, IPocoType Type)[args.Length];
            for( int iP = 0; iP < _parameters.Length; iP++ )
            {
                var p = _parameters[iP];
                var arg = args[iP];
                // The shared instance has no declaration of its own: its arguments come from the types alone.
                var info = new ExtGenericArgumentInfo( arg,
                                                       ExtNullabilityInfo.ForGenericArgument( arg, p._rootNotNull ),
                                                       Array.Empty<string?>(),
                                                       $"generic argument '{p.Name}' of '{instanceType:C}'" );
                var t = typeSystem.Register( monitor, info );
                if( t != null )
                {
                    arguments[iP] = (p, t);
                }
                else
                {
                    success = false;
                }
            }
            return success ? arguments : null;
        }
    }
}
